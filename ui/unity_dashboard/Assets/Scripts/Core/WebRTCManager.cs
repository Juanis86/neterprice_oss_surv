using System.Collections;
using Unity.WebRTC;
using UnityEngine;
using System.Reflection;

namespace Sentinel.UI.Core
{
    /// <summary>
    /// Singleton que inicializa y mantiene el loop de actualización de WebRTC.
    /// Unity WebRTC 3.x requiere StartCoroutine(WebRTC.Update()) en algún GameObject activo.
    /// </summary>
    public class WebRTCManager : MonoBehaviour
    {
        private static WebRTCManager _instance;
        private static bool _isInitialized = false;
        private static bool _runtimeInitialized = false;
        private Coroutine _updateCoroutine;

        public static WebRTCManager Instance
        {
            get
            {
                if (_instance == null && !_isInitialized)
                {
                    var go = new GameObject("WebRTCManager");
                    _instance = go.AddComponent<WebRTCManager>();
                    DontDestroyOnLoad(go);
                    _isInitialized = true;
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureWebRTCRuntime();
        }

        private void Start()
        {
            // Iniciar el update loop de WebRTC
            if (_updateCoroutine == null)
            {
                _updateCoroutine = StartCoroutine(WebRTC.Update());
                Debug.Log("✅ WebRTC Update loop started");
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                if (_updateCoroutine != null)
                {
                    StopCoroutine(_updateCoroutine);
                    _updateCoroutine = null;
                }

                _instance = null;
                _isInitialized = false;
                DisposeWebRTCRuntime();
            }
        }

        /// <summary>
        /// Asegura que el WebRTCManager está inicializado.
        /// Llamar antes de crear RTCPeerConnections.
        /// </summary>
        public static void EnsureInitialized()
        {
            var _ = Instance;
        }

        /// <summary>
        /// Permite ejecutar corutinas incluso cuando el componente original está desactivado.
        /// Útil para tareas de limpieza que se disparan desde OnDisable.
        /// </summary>
        public static Coroutine RunDetachedCoroutine(IEnumerator routine)
        {
            if (routine == null)
            {
                return null;
            }

            var instance = Instance;
            if (instance == null || !instance.isActiveAndEnabled)
            {
                Debug.LogWarning("⚠️ WebRTCManager.RunDetachedCoroutine: Instance no disponible para ejecutar la corutina");
                return null;
            }

            return instance.StartCoroutine(routine);
        }

        private static void EnsureWebRTCRuntime()
        {
            if (_runtimeInitialized)
            {
                return;
            }

            var initMethod = typeof(WebRTC).GetMethod("InitializeInternal", BindingFlags.NonPublic | BindingFlags.Static);
            if (initMethod != null)
            {
                try
                {
                    initMethod.Invoke(null, new object[] { true, false, NativeLoggingSeverity.Info });
                    _runtimeInitialized = true;
                    Debug.Log("✅ WebRTC runtime initialized");
                }
                catch (System.Exception ex)
                {
                    if (ex is TargetInvocationException tie &&
                        tie.InnerException is System.InvalidOperationException inner &&
                        inner.Message != null &&
                        inner.Message.IndexOf("Already initialized", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _runtimeInitialized = true;
                        Debug.Log("ℹ️ WebRTC runtime already initialized");
                    }
                    else
                    {
                        Debug.LogWarning($"⚠️ Unable to initialize WebRTC runtime via reflection: {ex.Message}");
                    }
                }
            }
            else
            {
                Debug.LogWarning("⚠️ WebRTC InitializeInternal method not found via reflection");
            }
        }

        private static void DisposeWebRTCRuntime()
        {
            if (!_runtimeInitialized)
            {
                return;
            }

            var disposeMethod = typeof(WebRTC).GetMethod("DisposeInternal", BindingFlags.NonPublic | BindingFlags.Static);
            if (disposeMethod != null)
            {
                try
                {
                    disposeMethod.Invoke(null, null);
                    _runtimeInitialized = false;
                    Debug.Log("🧹 WebRTC runtime disposed");
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"⚠️ Unable to dispose WebRTC runtime via reflection: {ex.Message}");
                }
            }
        }
    }
}
