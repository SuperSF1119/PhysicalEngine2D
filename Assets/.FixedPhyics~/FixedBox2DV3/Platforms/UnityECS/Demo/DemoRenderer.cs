using FixedBox2DV3.Integration.ECS;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace FixedBox2DV3.Demo
{
    /// <summary>
    /// Batch-renders all active dynamic bodies as colored quads using Graphics.DrawMeshInstanced.
    /// Supports up to 10000+ bodies at 60fps via instanced rendering.
    /// Attach to the same GameObject as DemoBootstrap.
    /// </summary>
    public class DemoRenderer : MonoBehaviour
    {
        [Header("Rendering")]
        public Material InstanceMaterial;
        public Color DynamicColor = new Color(0.2f, 0.6f, 1f, 1f);
        public Color WallColor = new Color(0.5f, 0.5f, 0.5f, 1f);

        Mesh _quadMesh;
        MaterialPropertyBlock _propBlock;
        Matrix4x4[] _matrices;
        Vector4[] _colors;
        float _boxSize;
        EntityQuery _cachedQuery;

        void Awake()
        {
            _quadMesh = CreateQuadMesh();
            _propBlock = new MaterialPropertyBlock();
            _matrices = new Matrix4x4[1023];
            _colors = new Vector4[1023];

            if (InstanceMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    InstanceMaterial = new Material(shader);
                    InstanceMaterial.enableInstancing = true;
                }
            }
        }

        void LateUpdate()
        {
            if (InstanceMaterial == null) return;
            if (Unity.Entities.World.DefaultGameObjectInjectionWorld == null) return;

            var em = Unity.Entities.World.DefaultGameObjectInjectionWorld.EntityManager;
            if (_cachedQuery == default)
            {
                _cachedQuery = em.CreateEntityQuery(
                    ComponentType.ReadOnly<PhysicsSlotMeta>(),
                    ComponentType.ReadOnly<FixedTransform2D>(),
                    ComponentType.ReadOnly<FixedMassData>());
            }

            var entities = _cachedQuery.ToEntityArray(Allocator.Temp);

            var bootstrap = GetComponent<DemoBootstrap>();
            _boxSize = bootstrap != null ? bootstrap.BoxHalfSize * 2f : 0.6f;

            int batchIdx = 0;

            for (int i = 0; i < entities.Length; i++)
            {
                var meta = em.GetComponentData<PhysicsSlotMeta>(entities[i]);
                if (meta.IsActive == 0) continue;

                var tf = em.GetComponentData<FixedTransform2D>(entities[i]);
                float px = (float)tf.P.X;
                float py = (float)tf.P.Y;
                float angle = (float)tf.Q.GetAngle();

                bool isStatic = meta.BodyType == (byte)BodyType.StaticBody;
                var mass = em.GetComponentData<FixedMassData>(entities[i]);
                float scale = isStatic ? Mathf.Max((float)mass.MinExtent * 2f, 4f) : _boxSize;

                _matrices[batchIdx] = Matrix4x4.TRS(
                    new Vector3(px, py, 0f),
                    Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg),
                    new Vector3(scale, scale, 1f));

                Color c = isStatic ? WallColor : DynamicColor;
                _colors[batchIdx] = new Vector4(c.r, c.g, c.b, c.a);

                batchIdx++;

                if (batchIdx >= 1023)
                {
                    FlushBatch(batchIdx);
                    batchIdx = 0;
                }
            }

            if (batchIdx > 0)
                FlushBatch(batchIdx);

            entities.Dispose();
        }

        void FlushBatch(int count)
        {
            _propBlock.SetVectorArray("_Color", _colors);
            Graphics.DrawMeshInstanced(_quadMesh, 0, InstanceMaterial, _matrices, count, _propBlock);
        }

        static Mesh CreateQuadMesh()
        {
            var mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0),
                new Vector3(0.5f, -0.5f, 0),
                new Vector3(0.5f, 0.5f, 0),
                new Vector3(-0.5f, 0.5f, 0),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.normals = new[]
            {
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
            };
            mesh.uv = new[]
            {
                new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(1, 1), new Vector2(0, 1),
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            if (_quadMesh != null)
                Destroy(_quadMesh);
        }
    }
}
