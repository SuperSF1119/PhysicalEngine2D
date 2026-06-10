using FixedBox2DV3.Integration.ECS;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace FixedBox2DV3.Demo
{
    /// <summary>
    /// On-screen stats overlay showing body/contact counts and FPS.
    /// Attach to the same GameObject as DemoBootstrap.
    /// </summary>
    public class DemoStatsDisplay : MonoBehaviour
    {
        float _fps;
        float _fpsTimer;
        int _frameCount;
        int _activeBodies;
        int _activeContacts;

        EntityQuery _bodyQuery;
        EntityQuery _contactQuery;
        GUIStyle _cachedStyle;
        string _fpsStr = "";
        string _bodiesStr = "";
        string _contactsStr = "";

        void Update()
        {
            _frameCount++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                _fps = _frameCount / _fpsTimer;
                _frameCount = 0;
                _fpsTimer = 0;
                _fpsStr = string.Concat("FPS: ", _fps.ToString("F1"));
            }

            if (Unity.Entities.World.DefaultGameObjectInjectionWorld == null) return;
            var em = Unity.Entities.World.DefaultGameObjectInjectionWorld.EntityManager;

            if (_bodyQuery == default)
            {
                _bodyQuery = em.CreateEntityQuery(
                    ComponentType.ReadOnly<PhysicsSlotMeta>(),
                    ComponentType.ReadOnly<FixedTransform2D>());
            }
            if (_contactQuery == default)
            {
                _contactQuery = em.CreateEntityQuery(
                    ComponentType.ReadOnly<ContactSlotMeta>());
            }

            var bodyEntities = _bodyQuery.ToEntityArray(Allocator.Temp);
            var contactEntities = _contactQuery.ToEntityArray(Allocator.Temp);

            int bodies = 0;
            for (int i = 0; i < bodyEntities.Length; i++)
                if (em.GetComponentData<PhysicsSlotMeta>(bodyEntities[i]).IsActive != 0) bodies++;

            int contacts = 0;
            for (int i = 0; i < contactEntities.Length; i++)
                if (em.GetComponentData<ContactSlotMeta>(contactEntities[i]).IsActive != 0) contacts++;

            if (bodies != _activeBodies)
            {
                _activeBodies = bodies;
                _bodiesStr = string.Concat("Active Bodies: ", _activeBodies.ToString());
            }
            if (contacts != _activeContacts)
            {
                _activeContacts = contacts;
                _contactsStr = string.Concat("Active Contacts: ", _activeContacts.ToString());
            }

            bodyEntities.Dispose();
            contactEntities.Dispose();
        }

        void OnGUI()
        {
            if (_cachedStyle == null)
            {
                _cachedStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                };
                _cachedStyle.normal.textColor = Color.white;
            }

            float y = 10;
            GUI.Label(new Rect(10, y, 400, 30), _fpsStr, _cachedStyle);
            y += 25;
            GUI.Label(new Rect(10, y, 400, 30), _bodiesStr, _cachedStyle);
            y += 25;
            GUI.Label(new Rect(10, y, 400, 30), _contactsStr, _cachedStyle);
            y += 25;
            GUI.Label(new Rect(10, y, 400, 30), "FixedBox2DV3 ECS Pipeline Demo", _cachedStyle);
        }
    }
}
