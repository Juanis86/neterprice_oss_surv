using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Sentinel.UI.Core;

namespace Sentinel.UI.Screens
{
    /// <summary>
    /// Pantalla de Mapa 3D (gemelo digital light) que visualiza tracks 3D en tiempo real.
    /// Renderiza un mundo 3D en un RenderTexture embebido en la UI.
    /// </summary>
    public class MapaScreen : MonoBehaviour, ITrackConsumer
    {
        [Header("Services")]
        private ThemeManager _themeManager;

        [Header("UI")]
        private RawImage _viewport;
        private RenderTexture _rt;

        [Header("3D World")]
        private Camera _worldCamera;
        private Transform _worldRoot;
        private Transform _actorsRoot;
        private GameObject _ground;

        // Tracks vivos
        private readonly Dictionary<string, GameObject> _trackActors = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, float> _trackExpiry = new Dictionary<string, float>();

        // Config
        private const float WORLD_SCALE = 1.0f; // metros → unidades Unity
        private const float TRACK_TTL = 5.0f;   // segundos sin updates para eliminar

        public void Initialize(ThemeManager themeManager)
        {
            _themeManager = themeManager;
            CreateUI();
            CreateWorld();
            Debug.Log("🌍 MapaScreen inicializada");
        }

        private void CreateUI()
        {
            // Viewport UI con RenderTexture
            var viewportGO = new GameObject("Viewport");
            viewportGO.transform.SetParent(transform, false);
            _viewport = viewportGO.AddComponent<RawImage>();
            var rect = _viewport.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            _rt = new RenderTexture(1920, 1080, 16, RenderTextureFormat.ARGB32);
            _rt.name = "MapaRT";
            _rt.Create();
        }

        private void CreateWorld()
        {
            var worldGO = new GameObject("WorldRoot");
            worldGO.transform.SetParent(transform, false);
            _worldRoot = worldGO.transform;

            _actorsRoot = new GameObject("Actors").transform;
            _actorsRoot.SetParent(_worldRoot, false);

            // Cámara 3D
            var camGO = new GameObject("WorldCamera");
            camGO.transform.SetParent(_worldRoot, false);
            _worldCamera = camGO.AddComponent<Camera>();
            _worldCamera.clearFlags = CameraClearFlags.SolidColor;
            _worldCamera.backgroundColor = _themeManager != null ? _themeManager.GetColor("background") : new Color(0.05f,0.05f,0.08f,1f);
            _worldCamera.transform.position = new Vector3(0, 25, -25);
            _worldCamera.transform.rotation = Quaternion.Euler(35, 45, 0);
            _worldCamera.targetTexture = _rt;
            _viewport.texture = _rt;

            // Luces básicas
            var lightGO = new GameObject("SunLight");
            lightGO.transform.SetParent(_worldRoot, false);
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white;
            light.intensity = 1.0f;
            light.transform.rotation = Quaternion.Euler(50, 30, 0);

            // Suelo: un plano con color
            _ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _ground.name = "Ground";
            _ground.transform.SetParent(_worldRoot, false);
            _ground.transform.localScale = new Vector3(2.5f, 1, 2.5f); // 25×25 m aprox
            var groundMat = new Material(Shader.Find("Standard"));
            var baseCol = _themeManager != null ? _themeManager.GetColor("surface") : new Color(0.1f, 0.12f, 0.16f, 1f);
            groundMat.color = baseCol;
            _ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

            // Grid visual (simple): líneas Gizmo-like (se dibujan en OnPostRender)
            camGO.AddComponent<SimpleGridOverlay>().color = new Color(1,1,1,0.06f);
        }

        // Recibe tracks 3D en tiempo real
        public void OnTrackReceived(global::Sentinel.V1.Track3D track)
        {
            if (track == null) return;
            string id = string.IsNullOrEmpty(track.TrackId) ? System.Guid.NewGuid().ToString() : track.TrackId;

            GameObject actor;
            if (!_trackActors.TryGetValue(id, out actor) || actor == null)
            {
                actor = CreateActor(id);
                _trackActors[id] = actor;
            }

            // Mapear coordenadas a Unity (Y arriba)
            Vector3 pos = new Vector3(track.X, track.Y, track.Z) * WORLD_SCALE;
            actor.transform.position = pos;

            // Orientación según velocidad
            Vector3 vel = new Vector3(track.Vx, track.Vy, track.Vz);
            if (vel.sqrMagnitude > 1e-3f)
            {
                var fwd = new Vector3(vel.x, 0, vel.z).normalized;
                if (fwd.sqrMagnitude > 0.1f)
                    actor.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            }

            // Color por velocidad (heatmap)
            var speed = new Vector3(track.Vx, track.Vy, track.Vz).magnitude;
            var color = SpeedToColor(speed);
            SetActorColor(actor, color);

            _trackExpiry[id] = Time.time + TRACK_TTL;
        }

        private GameObject CreateActor(string id)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = $"Track_{id}";
            go.transform.SetParent(_actorsRoot, false);
            go.transform.localScale = new Vector3(0.4f, 0.9f, 0.4f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(Shader.Find("Standard"));
            return go;
        }

        private void SetActorColor(GameObject actor, Color c)
        {
            var mr = actor.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != null)
            {
                mr.sharedMaterial.color = c;
                mr.sharedMaterial.SetColor("_EmissionColor", c * 0.3f);
                mr.sharedMaterial.EnableKeyword("_EMISSION");
            }
        }

        private Color SpeedToColor(float speed)
        {
            // 0 m/s → verde, 1.5 m/s → amarillo, 3 m/s → naranja, >3 → rojo
            if (speed < 1.5f) return Color.Lerp(new Color(0.2f,0.9f,0.3f), Color.yellow, speed / 1.5f);
            if (speed < 3.0f) return Color.Lerp(Color.yellow, new Color(1f,0.5f,0f), (speed - 1.5f) / 1.5f);
            return Color.red;
        }

        private void Update()
        {
            // Limpiar tracks expirados
            if (_trackExpiry.Count > 0)
            {
                _toRemove.Clear();
                foreach (var kv in _trackExpiry)
                {
                    if (Time.time >= kv.Value) _toRemove.Add(kv.Key);
                }
                foreach (var id in _toRemove)
                {
                    if (_trackActors.TryGetValue(id, out var actor) && actor != null) Destroy(actor);
                    _trackActors.Remove(id);
                    _trackExpiry.Remove(id);
                }
            }

            // Controles básicos de cámara: orbit y zoom con mouse
            HandleOrbitControls();
        }

        private readonly List<string> _toRemove = new List<string>();

        private float _yaw = 45f, _pitch = 35f, _distance = 30f;
        private Vector3 _target = Vector3.zero;

        private void HandleOrbitControls()
        {
            if (_worldCamera == null) return;

            if (Input.GetMouseButton(1)) // botón derecho rota
            {
                _yaw += Input.GetAxis("Mouse X") * 120f * Time.deltaTime;
                _pitch -= Input.GetAxis("Mouse Y") * 120f * Time.deltaTime;
                _pitch = Mathf.Clamp(_pitch, 10f, 80f);
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 1e-4f)
            {
                _distance *= (1f - scroll * 2f);
                _distance = Mathf.Clamp(_distance, 5f, 100f);
            }

            var rot = Quaternion.Euler(_pitch, _yaw, 0);
            var camPos = _target + rot * new Vector3(0, 0, -_distance);
            _worldCamera.transform.position = camPos;
            _worldCamera.transform.rotation = rot;
        }
    }

    /// <summary>
    /// Dibuja una grilla simple con GL.LINES encima del mundo para orientación.
    /// </summary>
    internal class SimpleGridOverlay : MonoBehaviour
    {
        public Color color = new Color(1,1,1,0.05f);
        public int half = 25;
        public float step = 1f;

        private Material _mat;

        private void OnEnable()
        {
            var shader = Shader.Find("Hidden/Internal-Colored");
            _mat = new Material(shader);
            _mat.hideFlags = HideFlags.DontSave;
            _mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
        }

        private void OnDisable()
        {
            if (_mat != null) Destroy(_mat);
        }

        private void OnPostRender()
        {
            if (_mat == null) return;
            _mat.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            GL.Color(color);
            for (float x = -half; x <= half; x += step)
            {
                GL.Vertex3(x, 0.01f, -half);
                GL.Vertex3(x, 0.01f, half);
            }
            for (float z = -half; z <= half; z += step)
            {
                GL.Vertex3(-half, 0.01f, z);
                GL.Vertex3(half, 0.01f, z);
            }
            GL.End();
            GL.PopMatrix();
        }
    }
}

