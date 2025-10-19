using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace Sentinel.UI.Utils
{
    /// <summary>
    /// Dispatcher para ejecutar callbacks en el hilo principal de Unity.
    ///
    /// Unity requiere que todas las operaciones de UI se ejecuten en el hilo principal.
    /// Este dispatcher permite encolar acciones desde threads secundarios (WebSocket, gRPC)
    /// para que se ejecuten de forma segura en el Update loop.
    ///
    /// Uso:
    ///   // Desde thread secundario (WebSocket/gRPC):
    ///   MainThreadDispatcher.Enqueue(() => {
    ///       UpdateCameraFeed(detection);
    ///   });
    ///
    /// Performance:
    /// - ConcurrentQueue: lock-free, O(1) enqueue/dequeue
    /// - Procesa hasta maxActionsPerFrame acciones por frame (evita frame drops)
    /// </summary>
    public class MainThreadDispatcher : MonoBehaviour
    {
        private static MainThreadDispatcher _instance;
        private static ConcurrentQueue<Action> _actionQueue = new ConcurrentQueue<Action>();

        /// <summary>
        /// Máximo de acciones a ejecutar por frame.
        /// Con 60 FPS tenemos ~16.6ms/frame. Si reservamos 4ms para UI:
        /// - 100 acciones @ 40µs/acción = 4ms
        /// </summary>
        private const int MAX_ACTIONS_PER_FRAME = 100;

        /// <summary>
        /// Singleton instance (auto-creada si no existe)
        /// </summary>
        public static MainThreadDispatcher Instance
        {
            get
            {
                if (_instance == null)
                {
                    // Buscar en escena
                    _instance = FindObjectOfType<MainThreadDispatcher>();

                    if (_instance == null)
                    {
                        // Crear GameObject automáticamente
                        GameObject go = new GameObject("MainThreadDispatcher");
                        _instance = go.AddComponent<MainThreadDispatcher>();
                        DontDestroyOnLoad(go);
                    }
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Debug.LogWarning("⚠️ MainThreadDispatcher: Múltiples instancias detectadas, destruyendo duplicado");
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            Debug.Log("✅ MainThreadDispatcher inicializado");
        }

        /// <summary>
        /// Encola una acción para ejecutar en el hilo principal.
        /// Thread-safe, puede llamarse desde cualquier thread.
        /// </summary>
        /// <param name="action">Acción a ejecutar en Unity Update</param>
        public static void Enqueue(Action action)
        {
            if (action == null)
            {
                Debug.LogError("❌ MainThreadDispatcher.Enqueue: action es null");
                return;
            }

            _actionQueue.Enqueue(action);
        }

        /// <summary>
        /// Procesa acciones encoladas en el Update loop.
        /// Limita a MAX_ACTIONS_PER_FRAME para evitar frame drops.
        /// </summary>
        private void Update()
        {
            int actionsProcessed = 0;

            while (actionsProcessed < MAX_ACTIONS_PER_FRAME && _actionQueue.TryDequeue(out Action action))
            {
                try
                {
                    action?.Invoke();
                    actionsProcessed++;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"❌ MainThreadDispatcher: Error ejecutando acción: {ex.Message}\n{ex.StackTrace}");
                }
            }

            // Advertencia si el queue está creciendo descontroladamente
            if (_actionQueue.Count > 500)
            {
                Debug.LogWarning($"⚠️ MainThreadDispatcher: Queue muy grande ({_actionQueue.Count} acciones pendientes). Posible backpressure.");
            }
        }

        /// <summary>
        /// Retorna el número de acciones pendientes en el queue.
        /// Útil para debugging y monitoreo.
        /// </summary>
        public static int PendingActionsCount => _actionQueue.Count;

        /// <summary>
        /// Limpia el queue (útil al cambiar de escena o resetear).
        /// </summary>
        public static void Clear()
        {
            while (_actionQueue.TryDequeue(out _)) { }
            Debug.Log("🧹 MainThreadDispatcher: Queue limpiado");
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                Clear();
                _instance = null;
                Debug.Log("🔚 MainThreadDispatcher destruido");
            }
        }

        #if UNITY_EDITOR
        /// <summary>
        /// Información de debugging para el Inspector
        /// </summary>
        private void OnGUI()
        {
            if (!Application.isPlaying) return;

            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 12;
            style.normal.textColor = _actionQueue.Count > 100 ? Color.yellow : Color.green;

            GUI.Label(new Rect(10, 10, 300, 25),
                $"MainThreadDispatcher Queue: {_actionQueue.Count}", style);
        }
        #endif
    }
}
