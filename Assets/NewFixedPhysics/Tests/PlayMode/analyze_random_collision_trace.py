#!/usr/bin/env python3
from __future__ import annotations

import argparse
import re
from collections import Counter, defaultdict
from dataclasses import dataclass, field
from pathlib import Path
from typing import Dict, Iterable, List, Optional, Sequence, Tuple


DEFAULT_TRACE = Path(__file__).with_name("RandomCollision1000_BroadNarrowTrace.md")
DEFAULT_OUTPUT_SUFFIX = "_IndependentAnalysis.md"
SENSOR_FLAG = 1 << 0

Aabb = Tuple[int, int, int, int]
PairKey = Tuple[str, int, int]


@dataclass(frozen=True)
class ShapeSnapshot:
    entity_index: int
    entity_id: int
    slot: int
    shape_id: int
    shape_type: int
    flags: int
    local_aabb: Aabb
    aabb: Aabb
    fat_aabb: Aabb
    anchor_cell: int
    cell_ids: Tuple[int, ...]

    @property
    def is_sensor(self) -> bool:
        return (self.flags & SENSOR_FLAG) != 0


@dataclass(frozen=True)
class UnityPair:
    cell_id: int
    pair_type: str
    result: str
    result_cell: int
    points: int
    shape_id_a: int
    shape_id_b: int
    entity_a: int
    entity_b: int
    slot_a: int
    slot_b: int

    @property
    def key(self) -> PairKey:
        return make_pair_key(self.pair_type, self.shape_id_a, self.shape_id_b)


@dataclass(frozen=True)
class IndependentPair:
    cell_id: int
    pair_type: str
    shape_a: ShapeSnapshot
    shape_b: ShapeSnapshot
    aabb_narrow_result: str

    @property
    def key(self) -> PairKey:
        return make_pair_key(self.pair_type, self.shape_a.shape_id, self.shape_b.shape_id)


@dataclass
class Snapshot:
    step: int
    index: int
    summary: Dict[str, int] = field(default_factory=dict)
    shapes: Dict[int, ShapeSnapshot] = field(default_factory=dict)
    unity_pairs: List[UnityPair] = field(default_factory=list)
    body_rows_truncated: Optional[Tuple[int, int]] = None
    pair_rows_truncated: Optional[Tuple[int, int]] = None


@dataclass
class TraceDocument:
    metadata: Dict[str, str]
    snapshots: List[Snapshot]


def parse_int(text: str, default: int = 0) -> int:
    text = text.strip()
    match = re.search(r"-?\d+", text)
    return int(match.group(0)) if match else default


def parse_aabb(text: str) -> Aabb:
    values = [int(part.strip()) for part in text.split(",") if part.strip()]
    if len(values) != 4:
        raise ValueError(f"Expected AABB as minX,minY,maxX,maxY, got: {text!r}")
    return values[0], values[1], values[2], values[3]


def parse_cells(text: str) -> Tuple[int, ...]:
    text = text.strip()
    if not text or text == "-":
        return ()
    return tuple(int(part.strip()) for part in text.split(",") if part.strip())


def split_table_row(line: str) -> List[str]:
    line = line.strip()
    if line.startswith("|"):
        line = line[1:]
    if line.endswith("|"):
        line = line[:-1]
    return [part.strip() for part in line.split("|")]


def parse_markdown_table(lines: Sequence[str], index: int) -> Tuple[List[Dict[str, str]], int]:
    while index < len(lines) and not lines[index].strip():
        index += 1

    if index >= len(lines) or not lines[index].lstrip().startswith("|"):
        return [], index

    headers = split_table_row(lines[index])
    index += 1
    if index < len(lines) and lines[index].lstrip().startswith("|"):
        index += 1

    rows: List[Dict[str, str]] = []
    while index < len(lines) and lines[index].lstrip().startswith("|"):
        values = split_table_row(lines[index])
        row = {headers[i]: values[i] if i < len(values) else "" for i in range(len(headers))}
        rows.append(row)
        index += 1

    return rows, index


def parse_summary(line: str) -> Dict[str, int]:
    summary: Dict[str, int] = {}
    line = line.strip()
    if line.startswith("Summary:"):
        line = line[len("Summary:") :]
    for part in line.split(","):
        if "=" not in part:
            continue
        key, value = part.split("=", 1)
        summary[key.strip()] = parse_int(value)
    return summary


def parse_body_row(row: Dict[str, str], slot: int) -> ShapeSnapshot:
    required = [
        f"shapeId{slot}",
        f"shapeType{slot}",
        f"shapeFlags{slot}",
        f"localAabb{slot}",
        f"aabb{slot}",
        f"fatAabb{slot}",
        f"anchorCell{slot}",
        f"cellIds{slot}",
    ]
    missing = [name for name in required if name not in row]
    if missing:
        raise ValueError(
            "Trace is missing schema v2 body columns: "
            + ", ".join(missing)
            + ". Regenerate the trace after running the updated Unity test."
        )

    return ShapeSnapshot(
        entity_index=parse_int(row["entityIndex"]),
        entity_id=parse_int(row["entityId"]),
        slot=slot,
        shape_id=parse_int(row[f"shapeId{slot}"]),
        shape_type=parse_int(row[f"shapeType{slot}"]),
        flags=parse_int(row[f"shapeFlags{slot}"]),
        local_aabb=parse_aabb(row[f"localAabb{slot}"]),
        aabb=parse_aabb(row[f"aabb{slot}"]),
        fat_aabb=parse_aabb(row[f"fatAabb{slot}"]),
        anchor_cell=parse_int(row[f"anchorCell{slot}"], -1),
        cell_ids=parse_cells(row[f"cellIds{slot}"]),
    )


def parse_pair_row(row: Dict[str, str]) -> UnityPair:
    return UnityPair(
        cell_id=parse_int(row["cellId"]),
        pair_type=row.get("pairType", "DD").strip() or "DD",
        result=row.get("result", "").strip(),
        result_cell=parse_int(row.get("resultCell", "-1"), -1),
        points=parse_int(row.get("points", "0")),
        shape_id_a=parse_int(row["shapeIdA"]),
        shape_id_b=parse_int(row["shapeIdB"]),
        entity_a=parse_int(row.get("entityA", "0")),
        entity_b=parse_int(row.get("entityB", "0")),
        slot_a=parse_int(row.get("slotA", "0")),
        slot_b=parse_int(row.get("slotB", "0")),
    )


def parse_trace(path: Path) -> TraceDocument:
    lines = path.read_text(encoding="utf-8").splitlines()
    metadata: Dict[str, str] = {}
    snapshots: List[Snapshot] = []
    current: Optional[Snapshot] = None

    index = 0
    while index < len(lines):
        line = lines[index].strip()

        if current is None:
            match = re.match(r"^([A-Za-z0-9_]+):\s*(.*)$", line)
            if match:
                metadata[match.group(1)] = match.group(2)

        step_match = re.match(r"^## Step\s+(\d+)\s+Snapshot\s+(\d+)", line)
        if step_match:
            current = Snapshot(step=int(step_match.group(1)), index=int(step_match.group(2)))
            snapshots.append(current)
            index += 1
            continue

        if current is not None and line.startswith("Summary:"):
            current.summary = parse_summary(line)
            index += 1
            continue

        if current is not None and line == "### Body Shape Cell Snapshot":
            rows, index = parse_markdown_table(lines, index + 1)
            for row in rows:
                for slot in (0, 1):
                    shape = parse_body_row(row, slot)
                    current.shapes[shape.shape_id] = shape
            continue

        if current is not None and line == "### Broadphase Pair To Narrowphase Result":
            rows, index = parse_markdown_table(lines, index + 1)
            current.unity_pairs = [parse_pair_row(row) for row in rows]
            continue

        if current is not None:
            body_trunc = re.match(r"^Body rows truncated:\s+(\d+)\s+of\s+(\d+)", line)
            if body_trunc:
                current.body_rows_truncated = (int(body_trunc.group(1)), int(body_trunc.group(2)))

            pair_trunc = re.match(r"^Pair rows truncated:\s+(\d+)\s+of\s+(\d+)", line)
            if pair_trunc:
                current.pair_rows_truncated = (int(pair_trunc.group(1)), int(pair_trunc.group(2)))

        index += 1

    return TraceDocument(metadata=metadata, snapshots=snapshots)


def make_pair_key(pair_type: str, shape_id_a: int, shape_id_b: int) -> PairKey:
    if pair_type == "DD" and shape_id_a > shape_id_b:
        shape_id_a, shape_id_b = shape_id_b, shape_id_a
    return pair_type, shape_id_a, shape_id_b


def aabb_overlaps(a: Aabb, b: Aabb) -> bool:
    return a[0] <= b[2] and a[2] >= b[0] and a[1] <= b[3] and a[3] >= b[1]


def clamp(value: int, min_value: int, max_value: int) -> int:
    if value < min_value:
        return min_value
    if value > max_value:
        return max_value
    return value


def cell_coord(world_q16: int, cell_size_inv_q16: int, max_index: int) -> int:
    return clamp((world_q16 * cell_size_inv_q16) >> 32, 0, max_index)


def cell_range(shape: ShapeSnapshot, grid_w: int, grid_h: int, cell_size_inv_q16: int) -> Tuple[int, int, int, int]:
    min_x = cell_coord(shape.aabb[0], cell_size_inv_q16, grid_w - 1)
    max_x = cell_coord(shape.aabb[2], cell_size_inv_q16, grid_w - 1)
    min_y = cell_coord(shape.aabb[1], cell_size_inv_q16, grid_h - 1)
    max_y = cell_coord(shape.aabb[3], cell_size_inv_q16, grid_h - 1)
    return min_x, max_x, min_y, max_y


def cells_from_range(bounds: Tuple[int, int, int, int], grid_w: int) -> Iterable[int]:
    min_x, max_x, min_y, max_y = bounds
    for y in range(min_y, max_y + 1):
        base = y * grid_w
        for x in range(min_x, max_x + 1):
            yield base + x


def owner_cell(
    a: ShapeSnapshot,
    b: ShapeSnapshot,
    grid_w: int,
    grid_h: int,
    cell_size_inv_q16: int,
) -> int:
    if not aabb_overlaps(a.fat_aabb, b.fat_aabb):
        return -1

    a_min_x, a_max_x, a_min_y, a_max_y = cell_range(a, grid_w, grid_h, cell_size_inv_q16)
    b_min_x, b_max_x, b_min_y, b_max_y = cell_range(b, grid_w, grid_h, cell_size_inv_q16)
    overlap_min_x = max(a_min_x, b_min_x)
    overlap_min_y = max(a_min_y, b_min_y)
    overlap_max_x = min(a_max_x, b_max_x)
    overlap_max_y = min(a_max_y, b_max_y)
    if overlap_min_x > overlap_max_x or overlap_min_y > overlap_max_y:
        return -1
    return overlap_min_x + overlap_min_y * grid_w


def predict_aabb_narrow(a: ShapeSnapshot, b: ShapeSnapshot) -> str:
    if a.is_sensor and b.is_sensor:
        return "SkippedSensorSensor"
    if not aabb_overlaps(a.aabb, b.aabb):
        return "AabbSeparated"
    if a.is_sensor or b.is_sensor:
        return "AabbSensorOverlap"
    return "AabbPotentialContact"


def rebuild_broadphase(snapshot: Snapshot, metadata: Dict[str, str]) -> List[IndependentPair]:
    grid_w = int(metadata["GridW"])
    grid_h = int(metadata["GridH"])
    cell_size_inv_q16 = int(metadata["CellSizeInvQ16"])

    shapes = list(snapshot.shapes.values())
    shapes_by_cell: Dict[int, List[ShapeSnapshot]] = defaultdict(list)
    for shape in shapes:
        bounds = cell_range(shape, grid_w, grid_h, cell_size_inv_q16)
        for cell_id in cells_from_range(bounds, grid_w):
            shapes_by_cell[cell_id].append(shape)

    emitted: Dict[PairKey, IndependentPair] = {}
    for cell_id in sorted(shapes_by_cell):
        cell_shapes = shapes_by_cell[cell_id]
        for i, candidate_a in enumerate(cell_shapes):
            for candidate_b in cell_shapes[i + 1 :]:
                if candidate_a.entity_index == candidate_b.entity_index:
                    continue

                pair_type = "DD"
                owner = owner_cell(candidate_a, candidate_b, grid_w, grid_h, cell_size_inv_q16)
                if owner != cell_id:
                    continue

                if candidate_a.shape_id > candidate_b.shape_id:
                    shape_a, shape_b = candidate_b, candidate_a
                else:
                    shape_a, shape_b = candidate_a, candidate_b

                key = make_pair_key(pair_type, shape_a.shape_id, shape_b.shape_id)
                if key in emitted:
                    continue

                emitted[key] = IndependentPair(
                    cell_id=cell_id,
                    pair_type=pair_type,
                    shape_a=shape_a,
                    shape_b=shape_b,
                    aabb_narrow_result=predict_aabb_narrow(shape_a, shape_b),
                )

    return sorted(emitted.values(), key=lambda pair: (pair.cell_id, pair.shape_a.shape_id, pair.shape_b.shape_id))


def validate_shape_cells(snapshot: Snapshot, metadata: Dict[str, str]) -> Tuple[int, int, List[str]]:
    grid_w = int(metadata["GridW"])
    grid_h = int(metadata["GridH"])
    cell_size_inv_q16 = int(metadata["CellSizeInvQ16"])
    anchor_mismatches = 0
    cell_mismatches = 0
    examples: List[str] = []

    for shape in snapshot.shapes.values():
        computed_range = cell_range(shape, grid_w, grid_h, cell_size_inv_q16)
        computed_cells = tuple(cells_from_range(computed_range, grid_w))
        expected_anchor = computed_cells[0] if computed_cells else -1

        if shape.anchor_cell != expected_anchor:
            anchor_mismatches += 1
            if len(examples) < 8:
                examples.append(
                    f"shape={shape.shape_id} anchor trace={shape.anchor_cell} computed={expected_anchor}"
                )

        if tuple(shape.cell_ids) != computed_cells:
            cell_mismatches += 1
            if len(examples) < 8:
                examples.append(
                    f"shape={shape.shape_id} cells trace={format_cells(shape.cell_ids)} computed={format_cells(computed_cells)}"
                )

    return anchor_mismatches, cell_mismatches, examples


def count_by_pair_type(pairs: Iterable[IndependentPair]) -> Counter:
    counter: Counter = Counter()
    for pair in pairs:
        counter[pair.pair_type] += 1
    return counter


def format_aabb(aabb: Aabb) -> str:
    return ",".join(str(value) for value in aabb)


def format_cells(cells: Sequence[int]) -> str:
    return ",".join(str(cell) for cell in cells) if cells else "-"


def markdown_table(headers: Sequence[str], rows: Iterable[Sequence[object]]) -> List[str]:
    lines = ["|" + "|".join(headers) + "|"]
    lines.append("|" + "|".join("---" for _ in headers) + "|")
    for row in rows:
        lines.append("|" + "|".join(str(item) for item in row) + "|")
    return lines


def pair_row(pair: IndependentPair, unity_result: str) -> List[object]:
    return [
        pair.cell_id,
        pair.pair_type,
        pair.aabb_narrow_result,
        unity_result or "-",
        pair.shape_a.entity_index,
        pair.shape_a.slot,
        pair.shape_a.shape_id,
        format_aabb(pair.shape_a.aabb),
        format_aabb(pair.shape_a.fat_aabb),
        pair.shape_b.entity_index,
        pair.shape_b.slot,
        pair.shape_b.shape_id,
        format_aabb(pair.shape_b.aabb),
        format_aabb(pair.shape_b.fat_aabb),
    ]


def select_pair_rows(pairs: Sequence[IndependentPair], max_rows: int) -> List[IndependentPair]:
    if max_rows < 0 or len(pairs) <= max_rows:
        return list(pairs)

    by_cell: Dict[int, List[IndependentPair]] = defaultdict(list)
    for pair in pairs:
        by_cell[pair.cell_id].append(pair)

    selected: List[IndependentPair] = []
    positions = {cell_id: 0 for cell_id in by_cell}
    cell_ids = sorted(by_cell)
    while len(selected) < max_rows:
        appended = False
        for cell_id in cell_ids:
            position = positions[cell_id]
            cell_pairs = by_cell[cell_id]
            if position >= len(cell_pairs):
                continue

            selected.append(cell_pairs[position])
            positions[cell_id] = position + 1
            appended = True
            if len(selected) >= max_rows:
                break

        if not appended:
            break

    return selected


def analyze_snapshot(
    snapshot: Snapshot,
    metadata: Dict[str, str],
    max_diff_rows: int,
    max_pair_rows: int,
) -> List[str]:
    independent_pairs = rebuild_broadphase(snapshot, metadata)
    independent_counts = count_by_pair_type(independent_pairs)
    unity_pair_map = {pair.key: pair for pair in snapshot.unity_pairs}
    independent_map = {pair.key: pair for pair in independent_pairs}

    unity_summary_total = snapshot.summary.get("bpDD", 0) + snapshot.summary.get("bpDS", 0)
    pair_rows_complete = snapshot.pair_rows_truncated is None and len(snapshot.unity_pairs) == unity_summary_total

    missing_from_unity = [key for key in independent_map if key not in unity_pair_map]
    extra_in_unity = [key for key in unity_pair_map if key not in independent_map]

    actual_result_counts = Counter(pair.result for pair in snapshot.unity_pairs)
    aabb_result_counts = Counter(pair.aabb_narrow_result for pair in independent_pairs)

    impossible_actual_hits: List[Tuple[IndependentPair, UnityPair]] = []
    aabb_potential_but_rejected = 0
    for key, pair in independent_map.items():
        unity_pair = unity_pair_map.get(key)
        if unity_pair is None:
            continue
        if pair.aabb_narrow_result == "AabbSeparated" and unity_pair.result in ("Contact", "SensorOverlap"):
            impossible_actual_hits.append((pair, unity_pair))
        if pair.aabb_narrow_result in ("AabbPotentialContact", "AabbSensorOverlap") and unity_pair.result == "RejectedByNarrowPhase":
            aabb_potential_but_rejected += 1

    anchor_mismatches, cell_mismatches, cell_examples = validate_shape_cells(snapshot, metadata)

    lines: List[str] = []
    lines.append(f"## Step {snapshot.step} Snapshot {snapshot.index}")
    lines.append("")
    lines.extend(
        markdown_table(
            ["metric", "value"],
            [
                ["unity bpDD", snapshot.summary.get("bpDD", 0)],
                ["unity bpDS", snapshot.summary.get("bpDS", 0)],
                ["unity contactOutputs", snapshot.summary.get("contactOutputs", 0)],
                ["unity sensorOutputs", snapshot.summary.get("sensorOutputs", 0)],
                ["unity pair rows written", len(snapshot.unity_pairs)],
                ["unity pair rows complete", "yes" if pair_rows_complete else "no"],
                ["independent bpDD", independent_counts.get("DD", 0)],
                ["independent bpDS", independent_counts.get("DS", 0)],
                ["independent total pairs", len(independent_pairs)],
                ["independent cells with pairs", len({pair.cell_id for pair in independent_pairs})],
                ["body shapes parsed", len(snapshot.shapes)],
                ["anchor mismatches", anchor_mismatches],
                ["cell-id mismatches", cell_mismatches],
            ],
        )
    )
    lines.append("")

    if snapshot.pair_rows_truncated is not None:
        written, total = snapshot.pair_rows_truncated
        lines.append(f"Pair rows were truncated in the Unity trace: {written} of {total} rows were written.")
        lines.append("")

    lines.append("### Narrow AABB Replay")
    lines.append("")
    lines.extend(
        markdown_table(
            ["result", "count"],
            sorted(aabb_result_counts.items()),
        )
    )
    lines.append("")
    lines.extend(
        markdown_table(
            ["unity result", "count"],
            sorted(actual_result_counts.items()),
        )
    )
    lines.append("")
    lines.extend(
        markdown_table(
            ["check", "count"],
            [
                ["actual contact/sensor while AABB separated", len(impossible_actual_hits)],
                ["AABB potential but Unity rejected", aabb_potential_but_rejected],
            ],
        )
    )
    lines.append("")

    if cell_examples:
        lines.append("### Shape Cell Diagnostics")
        lines.append("")
        for example in cell_examples:
            lines.append(f"- {example}")
        lines.append("")

    lines.append("### Broadphase Pair Set Diff")
    lines.append("")
    if pair_rows_complete:
        lines.extend(
            markdown_table(
                ["diff", "count"],
                [
                    ["independent missing from Unity", len(missing_from_unity)],
                    ["Unity extra vs independent", len(extra_in_unity)],
                ],
            )
        )
        lines.append("")
        append_pair_key_examples(lines, "Independent Missing From Unity", missing_from_unity, max_diff_rows)
        append_pair_key_examples(lines, "Unity Extra Vs Independent", extra_in_unity, max_diff_rows)
    else:
        lines.append("Unity pair rows are incomplete for this snapshot, so pair-set diff is limited to written rows.")
        lines.append("")
        lines.extend(
            markdown_table(
                ["partial diff", "count"],
                [
                    ["written Unity rows not found by independent replay", len(extra_in_unity)],
                    ["independent rows not present in written Unity sample", len(missing_from_unity)],
                ],
            )
        )
        lines.append("")

    lines.append("### Independent Pair Rows")
    lines.append("")
    if max_pair_rows == 0:
        lines.append("Pair row output disabled by --max-pair-rows 0.")
        lines.append("")
    else:
        selected_pairs = select_pair_rows(independent_pairs, max_pair_rows)
        lines.extend(
            markdown_table(
                [
                    "cellId",
                    "pairType",
                    "aabbNarrow",
                    "unityResult",
                    "entityA",
                    "slotA",
                    "shapeIdA",
                    "aabbA",
                    "fatAabbA",
                    "entityB",
                    "slotB",
                    "shapeIdB",
                    "aabbB",
                    "fatAabbB",
                ],
                (
                    pair_row(pair, unity_pair_map.get(pair.key).result if pair.key in unity_pair_map else "")
                    for pair in selected_pairs
                ),
            )
        )
        if max_pair_rows > 0 and len(independent_pairs) > max_pair_rows:
            lines.append("")
            lines.append(
                f"Independent pair rows sampled in this analysis: {len(selected_pairs)} of {len(independent_pairs)} "
                "using cell-balanced selection. Use --max-pair-rows -1 to write every row."
            )
        lines.append("")

    return lines


def append_pair_key_examples(lines: List[str], title: str, keys: Sequence[PairKey], max_rows: int) -> None:
    if not keys:
        return
    lines.append(f"#### {title}")
    lines.append("")
    rows = ([pair_type, shape_a, shape_b] for pair_type, shape_a, shape_b in keys[:max_rows])
    lines.extend(markdown_table(["pairType", "shapeIdA", "shapeIdB"], rows))
    if len(keys) > max_rows:
        lines.append("")
        lines.append(f"Rows truncated: {max_rows} of {len(keys)}.")
    lines.append("")


def select_snapshots(snapshots: Sequence[Snapshot], selector: str) -> List[Snapshot]:
    if selector == "all":
        return list(snapshots)
    if selector == "latest":
        return [snapshots[-1]] if snapshots else []
    wanted = int(selector)
    return [snapshot for snapshot in snapshots if snapshot.index == wanted or snapshot.step == wanted]


def output_path_for(input_path: Path) -> Path:
    stem = input_path.stem
    return input_path.with_name(stem + DEFAULT_OUTPUT_SUFFIX)


def build_report(
    trace: TraceDocument,
    source_path: Path,
    snapshots: Sequence[Snapshot],
    max_diff_rows: int,
    max_pair_rows: int,
) -> str:
    lines: List[str] = []
    lines.append("# RandomCollision1000 Independent Trace Analysis")
    lines.append("")
    lines.append(f"Source trace: {source_path}")
    lines.append("")
    lines.append(
        "The broadphase replay uses saved WorldAABB, FatAABB, grid metadata, and PairFinding owner-cell rules. "
        "The narrowphase replay is an AABB-only precheck; Unity Contact/SensorOverlap remains the authoritative full manifold/GJK result."
    )
    lines.append("")
    lines.append("## Metadata")
    lines.append("")
    lines.extend(markdown_table(["key", "value"], sorted(trace.metadata.items())))
    lines.append("")

    for snapshot in snapshots:
        lines.extend(analyze_snapshot(snapshot, trace.metadata, max_diff_rows, max_pair_rows))

    return "\n".join(lines) + "\n"


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Replay RandomCollision1000 broadphase/narrowphase trace data.")
    parser.add_argument(
        "trace",
        nargs="?",
        type=Path,
        default=DEFAULT_TRACE,
        help=f"Input trace markdown. Defaults to {DEFAULT_TRACE}",
    )
    parser.add_argument(
        "-o",
        "--output",
        type=Path,
        default=None,
        help="Output markdown path. Defaults to <trace>_IndependentAnalysis.md.",
    )
    parser.add_argument(
        "--snapshot",
        default="all",
        help="Snapshot selector: all, latest, a snapshot index, or a simulation step. Defaults to all.",
    )
    parser.add_argument(
        "--max-diff-rows",
        type=int,
        default=64,
        help="Maximum pair-key diff examples per snapshot.",
    )
    parser.add_argument(
        "--max-pair-rows",
        type=int,
        default=-1,
        help="Independent pair rows written per snapshot. Defaults to -1 (all rows). Use 0 to disable.",
    )
    return parser.parse_args()


def main() -> int:
    args = parse_args()
    input_path = args.trace
    output_path = args.output or output_path_for(input_path)

    try:
        trace = parse_trace(input_path)
    except ValueError as exc:
        raise SystemExit(str(exc))
    if not trace.snapshots:
        raise SystemExit(f"No snapshots found in {input_path}")

    selected = select_snapshots(trace.snapshots, args.snapshot)
    if not selected:
        raise SystemExit(f"No snapshots matched selector {args.snapshot!r}")

    required_metadata = ["GridW", "GridH", "CellSizeInvQ16"]
    missing_metadata = [name for name in required_metadata if name not in trace.metadata]
    if missing_metadata:
        raise SystemExit(
            "Trace is missing schema v2 metadata: "
            + ", ".join(missing_metadata)
            + ". Regenerate the trace after running the updated Unity test."
        )

    report = build_report(
        trace,
        input_path,
        selected,
        max_diff_rows=args.max_diff_rows,
        max_pair_rows=args.max_pair_rows,
    )
    output_path.write_text(report, encoding="utf-8")
    print(f"Wrote {output_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
