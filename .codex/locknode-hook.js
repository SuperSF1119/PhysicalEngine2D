#!/usr/bin/env node
'use strict';

// LOCKNODE_AUTO_GENERATED_HOOK

const fs = require('fs');
const net = require('net');
const path = require('path');
const { spawnSync } = require('child_process');

const DEFAULT_DELEGATE = 'c:\\Users\\Administrator\\.vscode\\extensions\\local-locknode.csharp-locknode-0.0.5\\bin\\codex-locknode-hook.js';
const ANALYZE_TIMEOUT_MS = 5000;
const MAX_ANALYZED_PATCH_FILES = 4;
const MAX_TEMP_NODE_CANDIDATES = 16;
const DENY_POLICY_TEXT = 'Locked targets may be read or searched, but not edited. Do not retry with alternate write commands, patching, or escalation unless the user unlocks or explicitly approves changing the lock policy.';
const METHOD_EDIT_GUIDANCE = [
    "When modifying code inside a method, first identify the exact target class and method, then edit only within that method's range.",
    'Do not use broad single-line text replacement, regex replacement, or whole-file replacement when the same or similar code may appear elsewhere in the file.',
    'Use a context-aware patch that includes the method signature or nearby unique lines. If the intended replacement matches more than one location, stop and inspect the matches before editing.',
    'After every edit, review the diff and confirm that only the intended method changed. If unrelated duplicated logic changed, revert that part before finishing.',
].join('\n\n');

const args = parseArgs(process.argv.slice(2));
const temporaryDocumentUris = new Set();
let input = '';

process.stdin.setEncoding('utf8');
process.stdin.on('data', (chunk) => {
    input += chunk;
});
process.stdin.on('end', () => {
    main(input).catch((error) => {
        if (args.analyzeText) {
            process.stderr.write(`${getErrorMessage(error)}\n`);
            process.exit(1);
        }

        denyHook(`LockNode hook failed: ${getErrorMessage(error)}`);
    });
});

if (process.stdin.isTTY) {
    main('').catch((error) => {
        if (args.analyzeText) {
            process.stderr.write(`${getErrorMessage(error)}\n`);
            process.exit(1);
        }

        denyHook(`LockNode hook failed: ${getErrorMessage(error)}`);
    });
}

async function main(rawInput) {
    if (args.analyzeText) {
        await runAnalyzeTextCommand(rawInput);
        return;
    }

    await runHook(rawInput);
}

async function runHook(rawInput) {
    const payload = parsePayload(rawInput);
    const workspace = resolveWorkspace(payload);
    const modificationDiagnostics = buildCodexModificationDiagnostics(payload, rawInput, workspace);

    writeDebugLog(workspace, modificationDiagnostics);
    await analyzePatchTextsForDiagnostics(payload, rawInput, workspace);

    const temporaryNodeDecision = await decideFallbackWithTemporaryNodes(
        payload,
        rawInput,
        workspace,
        modificationDiagnostics,
    );
    if (temporaryNodeDecision !== undefined) {
        writeDebugLog(workspace, {
            event: 'temporaryNodeDecision',
            ...temporaryNodeDecision,
        });

        if (temporaryNodeDecision.allowed) {
            allowHook(temporaryNodeDecision.reason);
        }

        await closeTemporaryNodeDocuments(workspace, 'temporary node decision denied');
        denyHook(temporaryNodeDecision.reason);
    }

    await runDelegateHook(rawInput, workspace);
}

async function runAnalyzeTextCommand(rawInput) {
    const workspace = resolveWorkspace({});
    const relativePath = args.relativePath ?? args.file ?? 'Assets/__LockNodeTemp__.cs';
    const content = getAnalyzeTextContent(rawInput);
    const result = await analyzeTextWithVsDocumentProvider(workspace, relativePath, content);

    process.stdout.write(`${JSON.stringify(result, undefined, 2)}\n`);
}

function getAnalyzeTextContent(rawInput) {
    if (typeof args.content === 'string') {
        return args.content;
    }

    if (typeof args.contentFile === 'string') {
        return fs.readFileSync(path.resolve(args.contentFile), 'utf8');
    }

    return rawInput;
}

async function analyzePatchTextsForDiagnostics(payload, rawInput, workspace) {
    const patchText = collectText(payload).join('\n') || rawInput;
    const documents = extractTemporaryCSharpDocuments(patchText, workspace)
        .slice(0, MAX_ANALYZED_PATCH_FILES);

    if (documents.length === 0) {
        return;
    }

    const analyses = [];
    const failures = [];

    for (const document of documents) {
        try {
            const result = await analyzeTextWithVsDocumentProvider(workspace, document.relativePath, document.content);
            analyses.push({
                relativePath: result.relativePath,
                uri: result.uri,
                fileHash: result.fileHash,
                nodeCount: countNodes(result.nodes),
                topNodes: summarizeNodes(result.nodes),
            });
        } catch (error) {
            failures.push({
                relativePath: document.relativePath,
                reason: getErrorMessage(error),
            });
        }
    }

    writeDebugLog(workspace, {
        event: 'analyzeText',
        reason: 'temporary C# patch text analyzed through VS document symbols',
        analyses,
        failures,
    });
}

function extractTemporaryCSharpDocuments(text, workspace) {
    return extractApplyPatchDocuments(text, workspace);
}

function extractApplyPatchDocuments(text, workspace) {
    const documents = [];
    const lines = text.split(/\r?\n/);
    let current;

    const flush = () => {
        if (current === undefined) {
            return;
        }

        const document = materializePatchDocument(current, workspace);
        if (document !== undefined) {
            documents.push(document);
        }

        current = undefined;
    };

    for (const line of lines) {
        const fileMatch = line.match(/^\*\*\* (Update|Add|Delete) File: (.+\.cs)\s*$/i);
        if (fileMatch !== null) {
            flush();
            current = {
                kind: fileMatch[1],
                relativePath: cleanPathCandidate(fileMatch[2], { allowSpaces: true }),
                lines: [],
            };
            continue;
        }

        if (/^\*\*\* End Patch\s*$/i.test(line)) {
            flush();
            continue;
        }

        if (current === undefined || current.kind === 'Delete') {
            continue;
        }

        if (/^@@/.test(line)) {
            current.lines.push(line);
            continue;
        }

        if (current.kind === 'Add') {
            if (line.startsWith('+')) {
                current.lines.push(line);
            }
            continue;
        }

        if (/^[ +\-]/.test(line)) {
            current.lines.push(line);
        }
    }

    flush();
    return documents;
}

function materializePatchDocument(patch, workspace) {
    if (patch.relativePath === undefined) {
        return undefined;
    }

    if (patch.kind === 'Add') {
        return {
            relativePath: patch.relativePath,
            content: `${patch.lines
                .filter((line) => line.startsWith('+'))
                .map((line) => line.slice(1))
                .join('\n')}\n`,
        };
    }

    if (patch.kind !== 'Update') {
        return undefined;
    }

    const fileLines = readWorkspaceFileLines(workspace, patch.relativePath);
    if (fileLines === undefined) {
        return undefined;
    }

    const updatedLines = applyPatchLines(fileLines, patch.lines);
    if (updatedLines === undefined) {
        return undefined;
    }

    return {
        relativePath: patch.relativePath,
        content: updatedLines.join('\n'),
    };
}

function applyPatchLines(fileLines, patchLines) {
    let lines = fileLines.slice();
    let hunk = [];

    const flushHunk = () => {
        if (hunk.length === 0) {
            return true;
        }

        const applied = applyPatchHunk(lines, hunk);
        hunk = [];
        if (applied === undefined) {
            return false;
        }

        lines = applied;
        return true;
    };

    for (const line of patchLines) {
        if (/^@@/.test(line)) {
            if (!flushHunk()) {
                return undefined;
            }
            continue;
        }

        hunk.push(line);
    }

    if (!flushHunk()) {
        return undefined;
    }

    return lines;
}

function applyPatchHunk(fileLines, hunk) {
    const oldLines = [];
    const newLines = [];

    for (const line of hunk) {
        if (line.startsWith(' ') || line.startsWith('-')) {
            oldLines.push(line.slice(1));
        }

        if (line.startsWith(' ') || line.startsWith('+')) {
            newLines.push(line.slice(1));
        }
    }

    if (oldLines.length === 0) {
        return undefined;
    }

    const startLine = findUniqueSequence(fileLines, oldLines);
    if (startLine === undefined) {
        return undefined;
    }

    return [
        ...fileLines.slice(0, startLine),
        ...newLines,
        ...fileLines.slice(startLine + oldLines.length),
    ];
}

function readWorkspaceFileLines(workspace, file) {
    if (typeof workspace !== 'string' || typeof file !== 'string') {
        return undefined;
    }

    const absolutePath = path.isAbsolute(file) ? file : path.resolve(workspace, file);
    const relativePath = path.relative(workspace, absolutePath);
    if (relativePath.startsWith('..') || path.isAbsolute(relativePath)) {
        return undefined;
    }

    try {
        return fs.readFileSync(absolutePath, 'utf8')
            .replace(/^\uFEFF/, '')
            .split(/\r?\n/);
    } catch {
        return undefined;
    }
}

function readWorkspaceFileText(workspace, file) {
    if (typeof workspace !== 'string' || typeof file !== 'string') {
        return undefined;
    }

    const absolutePath = path.isAbsolute(file) ? file : path.resolve(workspace, file);
    const relativePath = path.relative(workspace, absolutePath);
    if (relativePath.startsWith('..') || path.isAbsolute(relativePath)) {
        return undefined;
    }

    try {
        return fs.readFileSync(absolutePath, 'utf8').replace(/^\uFEFF/, '');
    } catch {
        return undefined;
    }
}

function findUniqueSequence(lines, sequence) {
    let foundAt;

    search:
    for (let index = 0; index <= lines.length - sequence.length; index += 1) {
        for (let offset = 0; offset < sequence.length; offset += 1) {
            if (lines[index + offset] !== sequence[offset]) {
                continue search;
            }
        }

        if (foundAt !== undefined) {
            return undefined;
        }

        foundAt = index;
    }

    return foundAt;
}

async function analyzeTextWithVsDocumentProvider(workspace, relativePath, content) {
    const ipc = readIpcMetadata(workspace);
    const request = {
        id: `codex-hook-${Date.now()}-${Math.random().toString(16).slice(2)}`,
        method: 'analyzeText',
        params: {
            relativePath: normalizeWorkspacePath(relativePath),
            content,
        },
    };

    const response = await sendPipeRequest(ipc.pipePath, request, ANALYZE_TIMEOUT_MS);
    if (response === null || response.ok !== true) {
        const error = response?.error;
        throw new Error(error?.message ?? 'VS analyzeText request failed');
    }

    if (typeof response.result?.temporaryDocumentUri === 'string') {
        temporaryDocumentUris.add(response.result.temporaryDocumentUri);
    }

    return response.result;
}

function readIpcMetadata(workspace) {
    const metadataPath = path.join(workspace, '.locknode', 'ipc.json');
    const metadata = JSON.parse(fs.readFileSync(metadataPath, 'utf8'));

    if (metadata.protocol !== 'locknode.namedPipe.v1') {
        throw new Error(`unsupported LockNode IPC protocol: ${String(metadata.protocol)}`);
    }

    if (metadata.active !== true || typeof metadata.pipePath !== 'string' || metadata.pipePath.length === 0) {
        throw new Error('LockNode named pipe is not active');
    }

    if (!Array.isArray(metadata.methods) || !metadata.methods.includes('analyzeText')) {
        throw new Error('LockNode named pipe does not expose analyzeText');
    }

    return metadata;
}

function sendPipeRequest(pipePath, request, timeoutMs) {
    return new Promise((resolve, reject) => {
        let settled = false;
        let buffer = '';
        const socket = net.createConnection(pipePath);
        const timer = setTimeout(() => {
            settle(() => reject(new Error(`LockNode named pipe timed out after ${timeoutMs}ms`)));
        }, timeoutMs);

        function settle(action) {
            if (settled) {
                return;
            }

            settled = true;
            clearTimeout(timer);
            socket.destroy();
            action();
        }

        socket.setEncoding('utf8');
        socket.on('connect', () => {
            socket.write(`${JSON.stringify(request)}\n`);
        });
        socket.on('data', (chunk) => {
            buffer += chunk;
            try {
                const response = JSON.parse(buffer.trim());
                settle(() => resolve(response));
            } catch {
                // Wait for the rest of the JSON response.
            }
        });
        socket.on('error', (error) => {
            settle(() => reject(error));
        });
        socket.on('end', () => {
            if (buffer.trim().length === 0) {
                settle(() => reject(new Error('LockNode named pipe closed without a response')));
                return;
            }

            try {
                const response = JSON.parse(buffer.trim());
                settle(() => resolve(response));
            } catch (error) {
                settle(() => reject(error));
            }
        });
    });
}

async function runDelegateHook(rawInput, workspace) {
    const delegate = path.resolve(args.delegate ?? process.env.LOCKNODE_HOOK_DELEGATE ?? DEFAULT_DELEGATE);
    if (!fs.existsSync(delegate)) {
        denyHook(`LockNode delegate hook not found: ${delegate}`);
    }

    const delegateArgs = [delegate];
    if (args.workspace !== undefined) {
        delegateArgs.push('--workspace', args.workspace);
    }

    if (args.debugLog !== undefined) {
        delegateArgs.push('--debug-log', args.debugLog);
    }

    const result = spawnSync(process.execPath, delegateArgs, {
        cwd: process.cwd(),
        input: rawInput,
        encoding: 'utf8',
        windowsHide: true,
    });

    writeDebugLog(workspace, {
        event: 'delegateHookResult',
        delegate,
        status: result.status,
        signal: result.signal,
        error: result.error?.message,
        stdoutBytes: byteLength(result.stdout),
        stderrBytes: byteLength(result.stderr),
        stdoutPreview: truncateText(result.stdout, 4000),
        stderrPreview: truncateText(result.stderr, 4000),
    });

    let stdout = result.stdout ?? '';

    if (delegateDenied(stdout)) {
        await closeTemporaryNodeDocuments(workspace, 'delegate hook denied');
        stdout = withAugmentedDelegateDenyReason(stdout);
    }

    if (stdout) {
        process.stdout.write(stdout);
    }

    if (result.stderr) {
        process.stderr.write(result.stderr);
    }

    if (result.error !== undefined) {
        denyHook(`LockNode delegate hook failed: ${result.error.message}`);
    }

    process.exit(result.status ?? 1);
}

function buildCodexModificationDiagnostics(payload, rawInput, workspace) {
    const texts = collectText(payload);
    const patchText = texts.join('\n') || rawInput;
    const commands = collectCommandFields(payload);
    const applyPatch = inspectApplyPatch(patchText, workspace);

    return {
        event: 'codexModification',
        payload: {
            parseOk: payload?.rawInput === undefined,
            toolName: getToolName(payload),
            cwd: typeof payload?.cwd === 'string' ? payload.cwd : undefined,
            topLevelKeys: payload !== null && typeof payload === 'object' ? Object.keys(payload) : [],
            rawInputBytes: byteLength(rawInput),
            rawInputPreview: truncateText(rawInput, 4000),
        },
        collectedText: {
            count: texts.length,
            bytes: byteLength(patchText),
            containsApplyPatch: /\*\*\*\s+(?:Update|Add|Delete) File:/i.test(patchText),
            csharpPaths: [...extractCSharpPathsFromText(patchText)].slice(0, 50),
        },
        commands: commands.map((command) => ({
            bytes: byteLength(command),
            preview: truncateText(command, 1000),
            csharpPaths: [...extractCSharpPathsFromText(command)].slice(0, 20),
        })),
        applyPatch,
    };
}

function collectCommandFields(value) {
    const commands = [];

    function visit(item) {
        if (Array.isArray(item)) {
            for (const child of item) {
                visit(child);
            }
            return;
        }

        if (item !== null && typeof item === 'object') {
            for (const [key, child] of Object.entries(item)) {
                if (typeof child === 'string' && /^(?:command|commandWindows|cmd|script)$/i.test(key)) {
                    commands.push(child);
                }
                visit(child);
            }
        }
    }

    visit(value);
    return commands;
}

function getToolName(payload) {
    if (payload === null || typeof payload !== 'object') {
        return '';
    }

    return String(payload.tool_name ?? payload.toolName ?? payload.name ?? payload.tool ?? '');
}

function inspectApplyPatch(text, workspace) {
    const files = [];
    const lines = text.split(/\r?\n/);
    let current;

    const flush = () => {
        if (current === undefined) {
            return;
        }

        files.push(inspectPatchFile(current, workspace));
        current = undefined;
    };

    for (const line of lines) {
        const fileMatch = line.match(/^\*\*\* (Update|Add|Delete) File: (.+\.cs)\s*$/i);
        if (fileMatch !== null) {
            flush();
            current = {
                kind: fileMatch[1],
                relativePath: cleanPathCandidate(fileMatch[2], { allowSpaces: true }),
                rawPath: fileMatch[2],
                hunks: [],
                currentHunk: [],
            };
            continue;
        }

        if (/^\*\*\* End Patch\s*$/i.test(line)) {
            flush();
            continue;
        }

        if (current === undefined || current.kind === 'Delete') {
            continue;
        }

        if (/^@@/.test(line)) {
            flushPatchHunk(current, line);
            continue;
        }

        if (current.kind === 'Add') {
            if (line.startsWith('+')) {
                current.currentHunk.push(line);
            }
            continue;
        }

        if (/^[ +\-]/.test(line)) {
            current.currentHunk.push(line);
        }
    }

    flush();

    return {
        fileCount: files.length,
        files,
    };
}

function flushPatchHunk(filePatch, header) {
    if (filePatch.currentHunk.length > 0) {
        filePatch.hunks.push({
            header: filePatch.currentHeader,
            lines: filePatch.currentHunk,
        });
    }

    filePatch.currentHeader = header;
    filePatch.currentHunk = [];
}

function inspectPatchFile(filePatch, workspace) {
    flushPatchHunk(filePatch, undefined);

    const summary = {
        kind: filePatch.kind,
        rawPath: filePatch.rawPath,
        relativePath: filePatch.relativePath,
        hunkCount: filePatch.hunks.length,
        delegateTargetMode: undefined,
        fallbackReason: undefined,
        hunks: [],
    };

    if (filePatch.relativePath === undefined) {
        summary.delegateTargetMode = 'none';
        summary.fallbackReason = 'could not parse C# file path';
        return summary;
    }

    if (filePatch.kind === 'Add' || filePatch.kind === 'Delete') {
        summary.delegateTargetMode = 'wholeFile';
        summary.fallbackReason = `${filePatch.kind} File is checked as whole file by delegate hook`;
        return summary;
    }

    const fileLines = readWorkspaceFileLines(workspace, filePatch.relativePath);
    if (fileLines === undefined) {
        summary.delegateTargetMode = 'wholeFile';
        summary.fallbackReason = 'workspace file could not be read; delegate hook will fall back to whole file';
        return summary;
    }

    if (filePatch.hunks.length === 0) {
        summary.delegateTargetMode = 'wholeFile';
        summary.fallbackReason = 'Update File patch has no hunk lines';
        return summary;
    }

    let allHunksUnique = true;
    let simulatedLines = fileLines;

    for (const hunk of filePatch.hunks) {
        const inspection = inspectPatchHunk(simulatedLines, hunk);
        summary.hunks.push(inspection);

        if (inspection.delegateTargetMode !== 'lineRange') {
            allHunksUnique = false;
        } else {
            const applied = applyPatchHunk(simulatedLines, hunk.lines);
            if (applied !== undefined) {
                simulatedLines = applied;
            }
        }
    }

    summary.delegateTargetMode = allHunksUnique ? 'lineRange' : 'wholeFile';
    if (!allHunksUnique) {
        summary.fallbackReason = 'at least one update hunk could not be uniquely located';
    }

    return summary;
}

function inspectPatchHunk(fileLines, hunk) {
    const oldLines = [];
    const newLines = [];

    for (const line of hunk.lines) {
        if (line.startsWith(' ') || line.startsWith('-')) {
            oldLines.push(line.slice(1));
        }

        if (line.startsWith(' ') || line.startsWith('+')) {
            newLines.push(line.slice(1));
        }
    }

    const positions = oldLines.length > 0 ? findSequencePositions(fileLines, oldLines, 20) : [];
    const summary = {
        header: hunk.header,
        oldLineCount: oldLines.length,
        newLineCount: newLines.length,
        removedLineCount: hunk.lines.filter((line) => line.startsWith('-')).length,
        addedLineCount: hunk.lines.filter((line) => line.startsWith('+')).length,
        contextLineCount: hunk.lines.filter((line) => line.startsWith(' ')).length,
        oldLinesPreview: oldLines.map((line) => truncateText(line, 300)),
        newLinesPreview: newLines.map((line) => truncateText(line, 300)),
        matchCount: positions.count,
        matchLines: positions.positions,
        delegateTargetMode: undefined,
        resolvedRange: undefined,
        fallbackReason: undefined,
    };

    if (oldLines.length === 0) {
        summary.delegateTargetMode = 'wholeFile';
        summary.fallbackReason = 'hunk has no old/context lines';
        return summary;
    }

    if (positions.count !== 1) {
        summary.delegateTargetMode = 'wholeFile';
        summary.fallbackReason = positions.count === 0
            ? 'old/context lines were not found in current file'
            : 'old/context lines matched more than once';
        return summary;
    }

    summary.delegateTargetMode = 'lineRange';
    summary.resolvedRange = resolveChangedLineRange(positions.positions[0], hunk.lines);
    return summary;
}

function resolveChangedLineRange(startLine, hunkLines) {
    let oldIndex = 0;
    let minLine = Number.MAX_SAFE_INTEGER;
    let maxLine = -1;

    for (const line of hunkLines) {
        if (line.startsWith(' ')) {
            oldIndex += 1;
            continue;
        }

        if (line.startsWith('-')) {
            const lineNumber = startLine + oldIndex;
            minLine = Math.min(minLine, lineNumber);
            maxLine = Math.max(maxLine, lineNumber);
            oldIndex += 1;
            continue;
        }

        if (line.startsWith('+')) {
            const lineNumber = startLine + oldIndex;
            minLine = Math.min(minLine, lineNumber);
            maxLine = Math.max(maxLine, lineNumber);
        }
    }

    if (maxLine < 0) {
        return undefined;
    }

    return {
        startLine: minLine,
        endLine: maxLine,
    };
}

function findSequencePositions(lines, sequence, limit) {
    const positions = [];
    let count = 0;

    search:
    for (let index = 0; index <= lines.length - sequence.length; index += 1) {
        for (let offset = 0; offset < sequence.length; offset += 1) {
            if (lines[index + offset] !== sequence[offset]) {
                continue search;
            }
        }

        count += 1;
        if (positions.length < limit) {
            positions.push(index);
        }
    }

    return { count, positions };
}

async function decideFallbackWithTemporaryNodes(payload, rawInput, workspace, modificationDiagnostics) {
    const toolName = getToolName(payload);
    const patchText = collectText(payload).join('\n') || rawInput;
    const commands = collectCommandFields(payload);

    const lockDocument = readLockDocument(workspace);
    if (lockDocument === undefined) {
        return undefined;
    }

    const staleRecord = lockDocument.records.find((record) => record.stale === true);
    if (staleRecord !== undefined) {
        return {
            allowed: false,
            reason: `temporary node strategy denied because stale lock exists: ${staleRecord.id ?? staleRecord.file ?? staleRecord.path}`,
            fallbackFiles,
        };
    }

    const hasPatchText = /apply_patch|patch/i.test(toolName) || /\*\*\*\s+Update File:/i.test(patchText);
    if (!hasPatchText) {
        return decideCommandFallbackWithTemporaryNodes(commands, workspace, lockDocument);
    }

    const fallbackFiles = (modificationDiagnostics.applyPatch?.files ?? [])
        .filter((file) => file.kind === 'Update'
            && file.relativePath !== undefined
            && file.delegateTargetMode === 'wholeFile');

    if (fallbackFiles.length === 0) {
        return undefined;
    }

    const parsedFiles = parseApplyPatchFiles(patchText)
        .filter((file) => file.kind === 'Update' && file.relativePath !== undefined);

    if (parsedFiles.length === 0) {
        return decideCommandFallbackWithTemporaryNodes(commands, workspace, lockDocument);
    }

    const decisions = [];
    let handledFallback = false;

    for (const filePatch of parsedFiles) {
        const relativePath = normalizeWorkspacePath(filePatch.relativePath);
        const fileFallback = fallbackFiles.some((file) => file.relativePath === relativePath);
        const pathOrFileLock = findPathOrFileLock(lockDocument.records, relativePath);
        if (pathOrFileLock !== undefined) {
            return {
                allowed: false,
                reason: `temporary node strategy denied by ${pathOrFileLock.scope} lock: ${pathOrFileLock.path ?? pathOrFileLock.file}`,
                file: relativePath,
                lock: summarizeLock(pathOrFileLock),
            };
        }

        const nodeLocks = lockDocument.records
            .filter((record) => record.scope === 'node'
                && normalizeWorkspacePath(record.file ?? '') === relativePath);

        if (!fileFallback) {
            const exactOverlap = findExactRangeLockOverlap(filePatch, workspace, nodeLocks);
            if (exactOverlap !== undefined) {
                return {
                    allowed: false,
                    reason: `temporary node strategy denied exact hunk overlap with locked node: ${exactOverlap.lock.name ?? exactOverlap.lock.fullName}`,
                    file: relativePath,
                    overlap: exactOverlap,
                };
            }
            continue;
        }

        handledFallback = true;

        const candidateBuild = buildTemporaryNodeCandidates(filePatch, workspace);
        if (!candidateBuild.canDecide) {
            writeDebugLog(workspace, {
                event: 'temporaryNodeDecisionSkipped',
                file: relativePath,
                reason: candidateBuild.reason,
                details: candidateBuild.details,
            });
            return undefined;
        }

        const candidateDecisions = [];
        for (const candidate of candidateBuild.candidates) {
            for (const change of candidate.changes) {
                const overlappingLock = nodeLocks.find((lock) => rangesOverlap(change.originalRange, lock.range));
                if (overlappingLock !== undefined) {
                    return {
                        allowed: false,
                        reason: `temporary node strategy denied candidate original range overlap with locked node: ${overlappingLock.name ?? overlappingLock.fullName}`,
                        file: relativePath,
                        candidate: candidate.index,
                        change,
                        lock: summarizeLock(overlappingLock),
                    };
                }
            }

            const analysis = await analyzeTextWithVsDocumentProvider(workspace, relativePath, candidate.content);
            const changeDecisions = [];

            for (const change of candidate.changes) {
                const containingNodes = findContainingNodes(analysis.nodes, change.temporaryRange);
                if (containingNodes.length === 0 && nodeLocks.length > 0) {
                    writeDebugLog(workspace, {
                        event: 'temporaryNodeDecisionSkipped',
                        file: relativePath,
                        reason: 'could not identify containing temporary node for changed range',
                        candidate: candidate.index,
                        change,
                    });
                    return undefined;
                }

                const lockedNode = containingNodes
                    .map((node) => nodeLocks.find((lock) => nodeMatchesLock(node, lock)))
                    .find((lock) => lock !== undefined);

                if (lockedNode !== undefined) {
                    return {
                        allowed: false,
                        reason: `temporary node strategy denied temporary node match with locked node: ${lockedNode.name ?? lockedNode.fullName}`,
                        file: relativePath,
                        candidate: candidate.index,
                        change,
                        containingNodes: containingNodes.map(summarizeNode),
                        lock: summarizeLock(lockedNode),
                    };
                }

                changeDecisions.push({
                    change,
                    containingNodes: containingNodes.map(summarizeNode),
                });
            }

            candidateDecisions.push({
                index: candidate.index,
                changes: changeDecisions,
                nodeCount: countNodes(analysis.nodes),
                topNodes: summarizeNodes(analysis.nodes),
            });
        }

        decisions.push({
            file: relativePath,
            fallbackReason: fallbackFiles.find((file) => file.relativePath === relativePath)?.fallbackReason,
            candidateCount: candidateBuild.candidates.length,
            candidates: candidateDecisions,
        });
    }

    if (!handledFallback) {
        return undefined;
    }

    return {
        allowed: true,
        reason: 'temporary node strategy allowed fallback patch; modified temporary nodes do not match locked nodes',
        decisions,
    };
}

async function decideCommandFallbackWithTemporaryNodes(commands, workspace, lockDocument) {
    if (!Array.isArray(commands) || commands.length === 0) {
        return undefined;
    }

    const commandText = commands.join('\n');
    if (/\*\*\*\s+(?:Update|Add|Delete) File:/i.test(commandText)) {
        return undefined;
    }

    const targetFiles = [...extractCSharpPathsFromText(commandText)];
    if (targetFiles.length === 0) {
        return undefined;
    }

    const decisions = [];
    let handledConservativeTarget = false;

    for (const targetFile of targetFiles) {
        const relativePath = normalizeWorkspacePath(targetFile);
        const pathOrFileLock = findPathOrFileLock(lockDocument.records, relativePath);
        if (pathOrFileLock !== undefined) {
            return {
                allowed: false,
                reason: `temporary node strategy denied by ${pathOrFileLock.scope} lock: ${pathOrFileLock.path ?? pathOrFileLock.file}`,
                file: relativePath,
                lock: summarizeLock(pathOrFileLock),
            };
        }

        const nodeLocks = lockDocument.records
            .filter((record) => record.scope === 'node'
                && normalizeWorkspacePath(record.file ?? '') === relativePath);

        if (nodeLocks.length === 0) {
            decisions.push({
                file: relativePath,
                reason: 'target file has no node locks',
            });
            continue;
        }

        handledConservativeTarget = true;
        const build = buildCommandTemporaryDocument(commandText, workspace, relativePath);
        if (!build.canDecide) {
            writeDebugLog(workspace, {
                event: 'temporaryNodeDecisionSkipped',
                file: relativePath,
                reason: build.reason,
                details: build.details,
            });
            return undefined;
        }

        if (build.noChange) {
            decisions.push({
                file: relativePath,
                strategy: build.strategy,
                reason: 'command would not change current file content',
            });
            continue;
        }

        for (const change of build.changes) {
            const overlappingLock = nodeLocks.find((lock) => rangesOverlap(change.originalRange, lock.range));
            if (overlappingLock !== undefined) {
                return {
                    allowed: false,
                    reason: `temporary node strategy denied command range overlap with locked node: ${overlappingLock.name ?? overlappingLock.fullName}`,
                    file: relativePath,
                    strategy: build.strategy,
                    change,
                    lock: summarizeLock(overlappingLock),
                };
            }
        }

        const analysis = await analyzeTextWithVsDocumentProvider(workspace, relativePath, build.content);
        const changeDecisions = [];
        for (const change of build.changes) {
            const containingNodes = findContainingNodes(analysis.nodes, change.temporaryRange);
            if (containingNodes.length === 0 && nodeLocks.length > 0) {
                writeDebugLog(workspace, {
                    event: 'temporaryNodeDecisionSkipped',
                    file: relativePath,
                    reason: 'could not identify containing temporary node for command-changed range',
                    strategy: build.strategy,
                    change,
                });
                return undefined;
            }

            const lockedNode = containingNodes
                .map((node) => nodeLocks.find((lock) => nodeMatchesLock(node, lock)))
                .find((lock) => lock !== undefined);

            if (lockedNode !== undefined) {
                return {
                    allowed: false,
                    reason: `temporary node strategy denied command temporary node match with locked node: ${lockedNode.name ?? lockedNode.fullName}`,
                    file: relativePath,
                    strategy: build.strategy,
                    change,
                    containingNodes: containingNodes.map(summarizeNode),
                    lock: summarizeLock(lockedNode),
                };
            }

            changeDecisions.push({
                change,
                containingNodes: containingNodes.map(summarizeNode),
            });
        }

        decisions.push({
            file: relativePath,
            strategy: build.strategy,
            changes: changeDecisions,
            nodeCount: countNodes(analysis.nodes),
            topNodes: summarizeNodes(analysis.nodes),
        });
    }

    if (!handledConservativeTarget && decisions.length === targetFiles.length) {
        return {
            allowed: true,
            reason: 'temporary node strategy allowed command; target files have no node locks',
            decisions,
        };
    }

    if (decisions.length === 0) {
        return undefined;
    }

    return {
        allowed: true,
        reason: 'temporary node strategy allowed command; command-modified temporary nodes do not match locked nodes',
        decisions,
    };
}

function buildCommandTemporaryDocument(commandText, workspace, relativePath) {
    if (isRemoveFinalNewlineCommand(commandText)) {
        return buildRemoveFinalNewlineDocument(workspace, relativePath);
    }

    return {
        canDecide: false,
        reason: 'command write shape is not supported by temporary node strategy',
        details: {
            supportedShapes: ['PowerShell ReadAllBytes/WriteAllBytes final newline removal'],
            commandPreview: truncateText(commandText, 1000),
        },
    };
}

function isRemoveFinalNewlineCommand(commandText) {
    return /ReadAllBytes/i.test(commandText)
        && /WriteAllBytes/i.test(commandText)
        && /\$bytes\.Length\s*-\s*1/i.test(commandText)
        && /-eq\s+10/i.test(commandText);
}

function buildRemoveFinalNewlineDocument(workspace, relativePath) {
    const content = readWorkspaceFileText(workspace, relativePath);
    if (content === undefined) {
        return {
            canDecide: false,
            reason: 'workspace file could not be read as text',
        };
    }

    const nextContent = content.replace(/\r?\n$/, '');
    if (nextContent === content) {
        return {
            canDecide: true,
            noChange: true,
            strategy: 'removeFinalNewline',
            content,
            changes: [],
        };
    }

    const lastContentLine = Math.max(0, nextContent.split(/\r?\n/).length - 1);
    return {
        canDecide: true,
        strategy: 'removeFinalNewline',
        content: nextContent,
        changes: [
            {
                kind: 'removeFinalNewline',
                originalRange: {
                    startLine: lastContentLine,
                    endLine: lastContentLine,
                },
                temporaryRange: {
                    startLine: lastContentLine,
                    endLine: lastContentLine,
                },
            },
        ],
    };
}

function parseApplyPatchFiles(text) {
    const files = [];
    const lines = text.split(/\r?\n/);
    let current;

    const flush = () => {
        if (current === undefined) {
            return;
        }

        if (current.currentHunk.length > 0) {
            current.hunks.push({
                header: current.currentHeader,
                lines: current.currentHunk,
            });
        }

        files.push({
            kind: current.kind,
            rawPath: current.rawPath,
            relativePath: current.relativePath,
            hunks: current.hunks,
        });
        current = undefined;
    };

    for (const line of lines) {
        const fileMatch = line.match(/^\*\*\* (Update|Add|Delete) File: (.+\.cs)\s*$/i);
        if (fileMatch !== null) {
            flush();
            current = {
                kind: fileMatch[1],
                rawPath: fileMatch[2],
                relativePath: cleanPathCandidate(fileMatch[2], { allowSpaces: true }),
                hunks: [],
                currentHeader: undefined,
                currentHunk: [],
            };
            continue;
        }

        if (/^\*\*\* End Patch\s*$/i.test(line)) {
            flush();
            continue;
        }

        if (current === undefined || current.kind === 'Delete') {
            continue;
        }

        if (/^@@/.test(line)) {
            if (current.currentHunk.length > 0) {
                current.hunks.push({
                    header: current.currentHeader,
                    lines: current.currentHunk,
                });
            }
            current.currentHeader = line;
            current.currentHunk = [];
            continue;
        }

        if (current.kind === 'Add') {
            if (line.startsWith('+')) {
                current.currentHunk.push(line);
            }
            continue;
        }

        if (/^[ +\-]/.test(line)) {
            current.currentHunk.push(line);
        }
    }

    flush();
    return files;
}

function readLockDocument(workspace) {
    const lockFilePath = path.join(workspace, '.locknode', 'locks.json');
    if (!fs.existsSync(lockFilePath)) {
        return {
            version: 1,
            records: [],
        };
    }

    try {
        const document = JSON.parse(fs.readFileSync(lockFilePath, 'utf8').replace(/^\uFEFF/, ''));
        if (document.version !== 1 || !Array.isArray(document.records)) {
            return undefined;
        }

        return document;
    } catch {
        return undefined;
    }
}

function findPathOrFileLock(records, relativePath) {
    return records.find((record) => {
        if (record.scope === 'path') {
            const lockedPath = normalizeWorkspacePath(record.path ?? '');
            return relativePath === lockedPath || relativePath.startsWith(`${lockedPath}/`);
        }

        if (record.scope === 'file') {
            return normalizeWorkspacePath(record.file ?? '') === relativePath;
        }

        return false;
    });
}

function findExactRangeLockOverlap(filePatch, workspace, nodeLocks) {
    const fileLines = readWorkspaceFileLines(workspace, filePatch.relativePath);
    if (fileLines === undefined) {
        return undefined;
    }

    for (const hunk of filePatch.hunks) {
        const oldLines = getOldLines(hunk.lines);
        if (oldLines.length === 0) {
            continue;
        }

        const positions = findSequencePositions(fileLines, oldLines, 2);
        if (positions.count !== 1) {
            continue;
        }

        const range = resolveChangedLineRange(positions.positions[0], hunk.lines);
        if (range === undefined) {
            continue;
        }

        const lock = nodeLocks.find((record) => rangesOverlap(range, record.range));
        if (lock !== undefined) {
            return {
                hunkHeader: hunk.header,
                range,
                lock: summarizeLock(lock),
            };
        }
    }

    return undefined;
}

function buildTemporaryNodeCandidates(filePatch, workspace) {
    const relativePath = normalizeWorkspacePath(filePatch.relativePath);
    const fileLines = readWorkspaceFileLines(workspace, relativePath);
    if (fileLines === undefined) {
        return {
            canDecide: false,
            reason: 'workspace file could not be read',
        };
    }

    const hunkChoices = [];
    let hasFallback = false;

    for (let hunkIndex = 0; hunkIndex < filePatch.hunks.length; hunkIndex += 1) {
        const hunk = filePatch.hunks[hunkIndex];
        const oldLines = getOldLines(hunk.lines);
        const newLines = getNewLines(hunk.lines);

        if (oldLines.length === 0) {
            return {
                canDecide: false,
                reason: 'hunk has no old/context lines',
                details: { hunkIndex, header: hunk.header },
            };
        }

        const positions = findSequencePositions(fileLines, oldLines, MAX_TEMP_NODE_CANDIDATES + 1);
        if (positions.count === 0) {
            return {
                canDecide: false,
                reason: 'old/context lines were not found in current file',
                details: { hunkIndex, header: hunk.header, oldLinesPreview: oldLines.map((line) => truncateText(line, 300)) },
            };
        }

        if (positions.count !== 1) {
            hasFallback = true;
        }

        hunkChoices.push({
            hunkIndex,
            header: hunk.header,
            hunkLines: hunk.lines,
            oldLines,
            newLines,
            positions: positions.positions.slice(0, MAX_TEMP_NODE_CANDIDATES),
            matchCount: positions.count,
        });
    }

    if (!hasFallback) {
        return {
            canDecide: false,
            reason: 'file patch did not require fallback handling',
        };
    }

    const combinations = buildHunkChoiceCombinations(hunkChoices, MAX_TEMP_NODE_CANDIDATES);
    if (combinations.length === 0) {
        return {
            canDecide: false,
            reason: 'no temporary patch candidates could be built',
        };
    }

    const candidates = [];
    for (let index = 0; index < combinations.length; index += 1) {
        const applications = combinations[index];
        const contentLines = applyApplications(fileLines, applications);
        if (contentLines === undefined) {
            continue;
        }

        candidates.push({
            index,
            content: contentLines.join('\n'),
            changes: applications.map((application) => ({
                hunkIndex: application.hunkIndex,
                header: application.header,
                matchCount: application.matchCount,
                originalStartLine: application.startLine,
                originalRange: resolveChangedLineRange(application.startLine, application.hunkLines)
                    ?? {
                        startLine: application.startLine,
                        endLine: application.startLine + Math.max(0, application.oldLines.length - 1),
                    },
                temporaryRange: resolveTemporaryChangedRange(application, applications),
                oldLinesPreview: application.oldLines.map((line) => truncateText(line, 300)),
                newLinesPreview: application.newLines.map((line) => truncateText(line, 300)),
            })),
        });
    }

    if (candidates.length === 0) {
        return {
            canDecide: false,
            reason: 'all temporary patch candidates failed to apply',
        };
    }

    return {
        canDecide: true,
        candidates,
    };
}

function buildHunkChoiceCombinations(hunkChoices, limit) {
    const combinations = [];

    function visit(index, selected) {
        if (combinations.length >= limit) {
            return;
        }

        if (index >= hunkChoices.length) {
            combinations.push(selected);
            return;
        }

        const choice = hunkChoices[index];
        for (const startLine of choice.positions) {
            visit(index + 1, [
                ...selected,
                {
                    ...choice,
                    startLine,
                },
            ]);
        }
    }

    visit(0, []);
    return combinations;
}

function applyApplications(fileLines, applications) {
    const sorted = applications
        .slice()
        .sort((left, right) => right.startLine - left.startLine);
    let lines = fileLines.slice();
    let previousStart;

    for (const application of sorted) {
        if (previousStart !== undefined && application.startLine + application.oldLines.length > previousStart) {
            return undefined;
        }

        const actualOldLines = lines.slice(application.startLine, application.startLine + application.oldLines.length);
        if (!arraysEqual(actualOldLines, application.oldLines)) {
            return undefined;
        }

        lines = [
            ...lines.slice(0, application.startLine),
            ...application.newLines,
            ...lines.slice(application.startLine + application.oldLines.length),
        ];
        previousStart = application.startLine;
    }

    return lines;
}

function resolveTemporaryChangedRange(application, applications) {
    const originalRange = resolveChangedLineRange(application.startLine, application.hunkLines)
        ?? {
            startLine: application.startLine,
            endLine: application.startLine + Math.max(0, application.oldLines.length - 1),
        };
    const shift = applications
        .filter((other) => other.startLine < application.startLine)
        .reduce((sum, other) => sum + other.newLines.length - other.oldLines.length, 0);
    const startLine = Math.max(0, originalRange.startLine + shift);
    const minimumEndLine = startLine + Math.max(0, application.newLines.length - 1);

    return {
        startLine,
        endLine: Math.max(startLine, originalRange.endLine + shift, minimumEndLine),
    };
}

function getOldLines(hunkLines) {
    return hunkLines
        .filter((line) => line.startsWith(' ') || line.startsWith('-'))
        .map((line) => line.slice(1));
}

function getNewLines(hunkLines) {
    return hunkLines
        .filter((line) => line.startsWith(' ') || line.startsWith('+'))
        .map((line) => line.slice(1));
}

function arraysEqual(left, right) {
    if (left.length !== right.length) {
        return false;
    }

    for (let index = 0; index < left.length; index += 1) {
        if (left[index] !== right[index]) {
            return false;
        }
    }

    return true;
}

function rangesOverlap(left, right) {
    if (left === undefined || right === undefined) {
        return false;
    }

    return Number(left.startLine) <= Number(right.endLine)
        && Number(right.startLine) <= Number(left.endLine);
}

function findContainingNodes(nodes, range) {
    const matches = [];

    function visit(node, ancestors) {
        const nextAncestors = [...ancestors, node];
        if (nodeContainsRange(node, range)) {
            matches.splice(0, matches.length, ...nextAncestors);
        }

        for (const child of node.subNodes ?? []) {
            visit(child, nextAncestors);
        }
    }

    for (const node of nodes ?? []) {
        visit(node, []);
    }

    return matches;
}

function nodeContainsRange(node, range) {
    if (node?.range === undefined || range === undefined) {
        return false;
    }

    return Number(node.range.startLine) <= Number(range.startLine)
        && Number(node.range.endLine) >= Number(range.endLine);
}

function nodeMatchesLock(node, lock) {
    if (node === undefined || lock === undefined || lock.scope !== 'node') {
        return false;
    }

    if (typeof node.identityHash === 'string'
        && typeof lock.identityHash === 'string'
        && node.identityHash === lock.identityHash) {
        return true;
    }

    return normalizeWorkspacePath(node.file ?? '') === normalizeWorkspacePath(lock.file ?? '')
        && node.kind === lock.kind
        && node.fullName === lock.fullName
        && String(node.signature ?? '') === String(lock.signature ?? '');
}

function summarizeNode(node) {
    return {
        kind: node.kind,
        name: node.name,
        fullName: node.fullName,
        signature: node.signature,
        identityHash: node.identityHash,
        range: node.range,
    };
}

function summarizeLock(lock) {
    return {
        id: lock.id,
        scope: lock.scope,
        file: lock.file,
        path: lock.path,
        kind: lock.kind,
        name: lock.name,
        fullName: lock.fullName,
        signature: lock.signature,
        identityHash: lock.identityHash,
        range: lock.range,
        stale: lock.stale === true,
    };
}

function delegateDenied(stdout) {
    if (typeof stdout !== 'string' || stdout.trim().length === 0) {
        return false;
    }

    try {
        const response = JSON.parse(stdout.trim());
        return response?.hookSpecificOutput?.permissionDecision === 'deny'
            || response?.decision === 'block';
    } catch {
        return /permissionDecision["']?\s*:\s*["']deny/i.test(stdout)
            || /LockNode denied/i.test(stdout);
    }
}

function withAugmentedDelegateDenyReason(stdout) {
    if (typeof stdout !== 'string' || stdout.trim().length === 0) {
        return stdout;
    }

    try {
        const response = JSON.parse(stdout.trim());
        if (typeof response?.hookSpecificOutput?.permissionDecisionReason === 'string') {
            response.hookSpecificOutput.permissionDecisionReason = augmentDenyReason(
                response.hookSpecificOutput.permissionDecisionReason,
            );
            return `${JSON.stringify(response)}\n`;
        }
    } catch {
        // Fall through and keep non-JSON hook output unchanged.
    }

    return stdout;
}

function augmentDenyReason(reason) {
    const parts = [String(reason ?? '').trim()].filter((part) => part.length > 0);
    if (!parts.some((part) => part.includes(DENY_POLICY_TEXT))) {
        parts.push(DENY_POLICY_TEXT);
    }

    if (!parts.some((part) => part.includes("When modifying code inside a method"))) {
        parts.push(METHOD_EDIT_GUIDANCE);
    }

    return parts.join('\n\n');
}

async function closeTemporaryNodeDocuments(workspace, reason) {
    try {
        const ipc = readIpcMetadata(workspace);
        const methods = Array.isArray(ipc.methods) ? ipc.methods : [];
        const results = [];

        if (temporaryDocumentUris.size > 0 && methods.includes('closeTemporaryDocument')) {
            for (const uri of [...temporaryDocumentUris]) {
                const response = await sendPipeRequest(ipc.pipePath, {
                    id: `codex-close-temp-${Date.now()}-${Math.random().toString(16).slice(2)}`,
                    method: 'closeTemporaryDocument',
                    params: { uri },
                }, ANALYZE_TIMEOUT_MS);
                results.push(response);
                if (response?.ok === true) {
                    temporaryDocumentUris.delete(uri);
                }
            }
        } else if (methods.includes('closeAllTemporaryDocuments')) {
            const response = await sendPipeRequest(ipc.pipePath, {
                id: `codex-close-all-temp-${Date.now()}-${Math.random().toString(16).slice(2)}`,
                method: 'closeAllTemporaryDocuments',
                params: {},
            }, ANALYZE_TIMEOUT_MS);
            results.push(response);
            if (response?.ok === true) {
                temporaryDocumentUris.clear();
            }
        } else {
            writeDebugLog(workspace, {
                event: 'closeTemporaryNodeDocuments',
                reason,
                closed: false,
                message: 'LockNode named pipe does not expose temporary document close methods',
                trackedUris: [...temporaryDocumentUris],
                methods,
            });
            return;
        }

        writeDebugLog(workspace, {
            event: 'closeTemporaryNodeDocuments',
            reason,
            closed: true,
            trackedUriCount: temporaryDocumentUris.size,
            results,
        });
    } catch (error) {
        writeDebugLog(workspace, {
            event: 'closeTemporaryNodeDocuments',
            reason,
            closed: false,
            error: getErrorMessage(error),
            trackedUris: [...temporaryDocumentUris],
        });
    }
}

function resolveWorkspace(payload) {
    if (isCurrentWorkspaceAlias(args.workspace)) {
        return path.resolve(payload.cwd ?? process.cwd());
    }

    return path.resolve(args.workspace);
}

function isCurrentWorkspaceAlias(value) {
    if (value === undefined || value === '') {
        return true;
    }

    const normalized = value.toLowerCase();
    return normalized === '.'
        || normalized === 'current'
        || normalized === 'cwd'
        || normalized === 'workspace';
}

function parseArgs(argv) {
    const parsed = {};

    for (let index = 0; index < argv.length; index += 1) {
        const arg = argv[index];

        if (arg === '--analyze-text') {
            parsed.analyzeText = true;
            continue;
        }

        if (arg === '--workspace') {
            parsed.workspace = argv[index + 1];
            index += 1;
            continue;
        }

        if (arg === '--debug-log') {
            parsed.debugLog = argv[index + 1];
            index += 1;
            continue;
        }

        if (arg === '--delegate') {
            parsed.delegate = argv[index + 1];
            index += 1;
            continue;
        }

        if (arg === '--relative-path' || arg === '--file') {
            parsed.relativePath = argv[index + 1];
            index += 1;
            continue;
        }

        if (arg === '--content') {
            parsed.content = argv[index + 1];
            index += 1;
            continue;
        }

        if (arg === '--content-file') {
            parsed.contentFile = argv[index + 1];
            index += 1;
        }
    }

    return parsed;
}

function parsePayload(rawInput) {
    if (rawInput.trim().length === 0) {
        return {};
    }

    try {
        return JSON.parse(rawInput);
    } catch {
        return { rawInput };
    }
}

function collectText(value) {
    if (typeof value === 'string') {
        return [value];
    }

    if (Array.isArray(value)) {
        return value.flatMap(collectText);
    }

    if (value !== null && typeof value === 'object') {
        return Object.values(value).flatMap(collectText);
    }

    return [];
}

function countNodes(nodes) {
    if (!Array.isArray(nodes)) {
        return 0;
    }

    let count = 0;
    for (const node of nodes) {
        count += 1 + countNodes(node.subNodes);
    }

    return count;
}

function summarizeNodes(nodes) {
    if (!Array.isArray(nodes)) {
        return [];
    }

    return nodes.map((node) => ({
        kind: node.kind,
        name: node.name,
        fullName: node.fullName,
        range: node.range,
        childCount: Array.isArray(node.subNodes) ? node.subNodes.length : 0,
    }));
}

function cleanPathCandidate(value, { allowSpaces = false } = {}) {
    if (typeof value !== 'string') {
        return undefined;
    }

    let cleaned = value.trim();
    if (cleaned.length === 0) {
        return undefined;
    }

    cleaned = cleaned.replace(/^['"`]+|['"`]+$/g, '');
    cleaned = cleaned.replace(/^[ab]\//, '');
    cleaned = cleaned.replace(/[),.;:]+$/g, '');

    if (!allowSpaces && /\s/.test(cleaned) && !path.isAbsolute(cleaned)) {
        return undefined;
    }

    return normalizeWorkspacePath(cleaned);
}

function extractCSharpPathsFromText(text) {
    const files = new Set();
    const patterns = [
        {
            pattern: /["'`](?<path>(?:[A-Za-z]:)?[^"'`\r\n]*?\.cs)["'`]/gi,
            allowSpaces: true,
        },
        {
            pattern: /\b(?<path>[A-Za-z]:[\\/][^\s"'`<>|]*?\.cs)\b/gi,
            allowSpaces: false,
        },
        {
            pattern: /(?:^|[\s"'`(<])(?<path>(?:\.{1,2}[\\/])?(?:[A-Za-z0-9_.~$()-]+[\\/])+[A-Za-z0-9_.~$()-]+\.cs)\b/gi,
            allowSpaces: false,
        },
    ];

    for (const { pattern, allowSpaces } of patterns) {
        let match = pattern.exec(text);
        while (match !== null) {
            const file = cleanPathCandidate(match.groups?.path, { allowSpaces });
            if (file !== undefined && file.endsWith('.cs')) {
                files.add(file);
            }
            match = pattern.exec(text);
        }
    }

    return files;
}

function normalizeWorkspacePath(value) {
    return String(value)
        .replace(/\\/g, '/')
        .replace(/\/+/g, '/')
        .replace(/^\.\//, '')
        .replace(/^\/+/, '')
        .replace(/\/+$/, '');
}

function byteLength(value) {
    if (typeof value !== 'string') {
        return 0;
    }

    return Buffer.byteLength(value, 'utf8');
}

function truncateText(value, maxLength) {
    if (typeof value !== 'string') {
        return undefined;
    }

    if (value.length <= maxLength) {
        return value;
    }

    return `${value.slice(0, maxLength)}...<truncated ${value.length - maxLength} chars>`;
}

function writeDebugLog(workspace, entry) {
    if (typeof args.debugLog !== 'string' || args.debugLog.length === 0) {
        return;
    }

    try {
        const debugLogPath = path.resolve(workspace, args.debugLog);
        fs.mkdirSync(path.dirname(debugLogPath), { recursive: true });
        fs.appendFileSync(debugLogPath, `${JSON.stringify({
            timestamp: new Date().toISOString(),
            workspace,
            ...entry,
        })}\n`, 'utf8');
    } catch {
        // Diagnostics must not decide hook enforcement.
    }
}

function denyHook(reason) {
    process.stdout.write(`${JSON.stringify({
        hookSpecificOutput: {
            hookEventName: 'PreToolUse',
            permissionDecision: 'deny',
            permissionDecisionReason: augmentDenyReason(reason),
        },
    })}\n`);
    process.exit(0);
}

function allowHook(reason) {
    process.stdout.write(`LockNode allowed: ${reason}\n`);
    process.exit(0);
}

function getErrorMessage(error) {
    return error instanceof Error ? error.message : String(error);
}
