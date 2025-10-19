using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.WebRTC;
using UnityEngine;
using UnityEngine.UI;
using Sentinel.UI.Core;

namespace Sentinel.UI.Components
{
    /// <summary>
    /// Recibe stream WebRTC y lo muestra en un RawImage.
    /// Usa CPU para decodificación (GPU reservada para modelos IA)
    /// Latencia ultra-baja para aplicaciones de vigilancia en tiempo real.
    /// Compatible con Unity WebRTC 3.x API
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class WebRTCVideoReceiver : MonoBehaviour
    {
        public event System.Action FirstFrameReceived;
        public event System.Action<string> ConnectionError;
        [Header("WebRTC Configuration")]
        [Tooltip("URL del servidor WebRTC (ej: http://localhost:8889/sample_1/whep)")]
        public string webrtcUrl = "http://localhost:8889/sample_1/whep";

        [Tooltip("Auto-reconnect en caso de desconexión")]
        public bool autoReconnect = true;

        [Tooltip("Intervalo de reconnect en segundos")]
        public float reconnectInterval = 5f;

        private RawImage targetImage;
        private RTCPeerConnection peerConnection;
        private VideoStreamTrack videoTrack;
        private Texture receivedTexture;

        private bool isConnected = false;
        private float lastReconnectTime = 0f;
        private bool shouldConnect = false;
        private string whepResourceUrl;
        private string localIceUfrag;
        private string localIcePwd;
        private readonly Queue<string> pendingIceFragments = new Queue<string>();
        private bool isSendingIceFragment = false;
        private Coroutine iceSendCoroutine;
        private bool endOfCandidatesSent = false;
        private bool hasLoggedFirstFrame = false;

        private void Awake()
        {
            targetImage = GetComponent<RawImage>();
        }

        private void Start()
        {
            // Solo conectar si shouldConnect está activado
            // Esto se activa cuando SetWebRTCUrl es llamado
            if (shouldConnect)
            {
                StartConnection();
            }
        }

        /// <summary>
        /// Inicia la conexión WebRTC con la URL configurada.
        /// Llamar después de configurar webrtcUrl.
        /// </summary>
        public void StartConnection()
        {
            shouldConnect = true;
            endOfCandidatesSent = false;
            hasLoggedFirstFrame = false;

            // Asegurar que WebRTCManager está inicializado
            WebRTCManager.EnsureInitialized();

            // Si ya pasó Start(), iniciar inmediatamente
            if (enabled && gameObject.activeInHierarchy)
            {
                StartCoroutine(ConnectToWebRTC());
            }
        }

        private IEnumerator ConnectToWebRTC()
        {
            Debug.Log($"🔌 Iniciando conexión WebRTC a: {webrtcUrl}");
            Debug.Log("✅ WebRTCVideoReceiver v2.0 - Con fix de UploadHandlerRaw para SDP");

            // Configuración ICE servers (STUN)
            var configuration = new RTCConfiguration
            {
                iceServers = new[]
                {
                    new RTCIceServer { urls = new[] { "stun:stun.l.google.com:19302" } }
                }
            };

            peerConnection = new RTCPeerConnection(ref configuration);

            // Handlers de eventos
            peerConnection.OnIceConnectionChange = state =>
            {
                Debug.Log($"🔌 WebRTC ICE Connection State: {state}");
                isConnected = (state == RTCIceConnectionState.Connected);
            };

            peerConnection.OnIceCandidate = candidate =>
            {
                if (candidate == null || string.IsNullOrEmpty(candidate.Candidate))
                {
                    return;
                }

                string candidateLine = candidate.Candidate.Trim();
                if (!candidateLine.StartsWith("candidate:"))
                {
                    candidateLine = $"candidate:{candidateLine}";
                }

                Debug.Log($"❄️ ICE candidate gathered: {candidateLine}");
                QueueIceFragment(BuildIceFragment(candidateLine));
            };

            peerConnection.OnIceGatheringStateChange = state =>
            {
                Debug.Log($"🧊 ICE gathering state: {state}");
                if (state == RTCIceGatheringState.Complete)
                {
                    if (!endOfCandidatesSent)
                    {
                        QueueIceFragment(BuildIceFragment(null));
                        endOfCandidatesSent = true;
                    }
                }
            };

            peerConnection.OnTrack = e =>
            {
                Debug.Log($"📺 WebRTC Track recibido: {e.Track.Kind}");

                if (e.Track is VideoStreamTrack video)
                {
                    videoTrack = video;
                    videoTrack.OnVideoReceived += OnVideoFrameReceived;
                    Debug.Log($"✅ VideoStreamTrack asignado, Texture disponible");
                }
            };

            // Agregar transceiver para recibir video
            peerConnection.AddTransceiver(TrackKind.Video, new RTCRtpTransceiverInit
            {
                direction = RTCRtpTransceiverDirection.RecvOnly
            });

            // Crear oferta
            var offer = peerConnection.CreateOffer();
            yield return offer;

            if (!offer.IsError)
            {
                var desc = offer.Desc;
                ExtractLocalIceParameters(desc.sdp);
                var setLocalDesc = peerConnection.SetLocalDescription(ref desc);
                yield return setLocalDesc;

                if (!setLocalDesc.IsError)
                {
                    // Enviar oferta al servidor WHEP
                    yield return SendOfferToServer(desc.sdp);
                }
                else
                {
                    Debug.LogError($"❌ Error setting local description: {setLocalDesc.Error.message}");
                }
            }
            else
            {
                Debug.LogError($"❌ Error creating offer: {offer.Error.message}");
            }
        }

        private IEnumerator SendOfferToServer(string sdp)
        {
            Debug.Log($"📤 Sending SDP offer to: {webrtcUrl} ({sdp.Length} bytes)");

            // Enviar oferta SDP al servidor MediaMTX via HTTP POST
            // Usar UploadHandlerRaw para enviar SDP como raw body (no form data)
            byte[] sdpBytes = System.Text.Encoding.UTF8.GetBytes(sdp);
            var www = new UnityEngine.Networking.UnityWebRequest(webrtcUrl, "POST");
            www.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(sdpBytes);
            www.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "application/sdp");

            using (www)
            {
                yield return www.SendWebRequest();

                Debug.Log($"📥 Server response: {www.responseCode} - {www.result}");

                if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    string answerSdp = www.downloadHandler.text;
                    var locationHeader = www.GetResponseHeader("Location");
                    whepResourceUrl = ResolveWhepResourceUrl(locationHeader);

                    if (string.IsNullOrEmpty(whepResourceUrl))
                    {
                        Debug.LogWarning("⚠️ WHEP server did not return Location header. Trickle ICE disabled.");
                    }
                    else
                    {
                        Debug.Log($"🔗 WHEP resource URL: {whepResourceUrl}");
                        TrySendPendingIceFragments();
                    }

                    Debug.Log($"✅ Received SDP answer from server ({answerSdp.Length} bytes)");

                    var answer = new RTCSessionDescription
                    {
                        type = RTCSdpType.Answer,
                        sdp = answerSdp
                    };

                    var setRemoteDesc = peerConnection.SetRemoteDescription(ref answer);
                    yield return setRemoteDesc;

                    if (setRemoteDesc.IsError)
                    {
                        Debug.LogError($"❌ Error setting remote description: {setRemoteDesc.Error.message}");
                    }
                    else
                    {
                        Debug.Log("✅ WebRTC connection established!");
                    }
                }
                else
                {
                    Debug.LogError($"❌ Error sending offer to server: {www.error} (Code: {www.responseCode})");
                    if (www.downloadHandler != null && !string.IsNullOrEmpty(www.downloadHandler.text))
                    {
                        Debug.LogError($"   Response body: {www.downloadHandler.text}");
                    }
                    try { ConnectionError?.Invoke(www.error ?? $"HTTP {www.responseCode}"); } catch { }
                }
            }
        }

        private void OnVideoFrameReceived(Texture texture)
        {
            if (targetImage != null && texture != null)
            {
                receivedTexture = texture;
                targetImage.texture = receivedTexture;
                targetImage.color = Color.white; // Asegurar que no esté oscurecido
                if (!hasLoggedFirstFrame)
                {
                    hasLoggedFirstFrame = true;
                    Debug.Log($"🎬 Video frame received: {texture.width}x{texture.height}");
                    try { FirstFrameReceived?.Invoke(); } catch { }
                }
            }
            else
            {
                Debug.LogWarning($"⚠️ OnVideoFrameReceived: targetImage={targetImage != null}, texture={texture != null}");
            }
        }

        private void Update()
        {
            // Actualizar textura del video track si está disponible
            if (videoTrack != null && targetImage != null)
            {
                var texture = videoTrack.Texture;
                if (texture != null && texture != receivedTexture)
                {
                    receivedTexture = texture;
                    targetImage.texture = receivedTexture;
                    targetImage.color = Color.white;
                    if (!hasLoggedFirstFrame)
                    {
                        hasLoggedFirstFrame = true;
                        Debug.Log($"🎬 Video texture actualizada: {texture.width}x{texture.height}");
                    }
                }
            }

            // Auto-reconnect logic
            if (autoReconnect && !isConnected && peerConnection != null)
            {
                if (Time.time - lastReconnectTime > reconnectInterval)
                {
                    Debug.Log("🔄 Attempting WebRTC reconnection...");
                    lastReconnectTime = Time.time;
                    Cleanup();
                    StartConnection();
                }
            }
        }

        private void Cleanup()
        {
            if (!string.IsNullOrEmpty(whepResourceUrl))
            {
                StartCoroutineSafe(SendDeleteToServer(whepResourceUrl));
            }

            if (iceSendCoroutine != null)
            {
                StopCoroutine(iceSendCoroutine);
                iceSendCoroutine = null;
            }

            pendingIceFragments.Clear();
            isSendingIceFragment = false;
            whepResourceUrl = null;
            localIceUfrag = null;
            localIcePwd = null;
            endOfCandidatesSent = false;
            hasLoggedFirstFrame = false;

            if (videoTrack != null)
            {
                videoTrack.OnVideoReceived -= OnVideoFrameReceived;
                videoTrack.Dispose();
                videoTrack = null;
            }

            if (peerConnection != null)
            {
                peerConnection.Close();
                peerConnection.Dispose();
                peerConnection = null;
            }

            receivedTexture = null;
            isConnected = false;
        }

        private void OnDestroy()
        {
            Cleanup();
        }

        private void OnDisable()
        {
            // Asegura liberar recursos si el componente se desactiva temporalmente
            Cleanup();
        }

        private void ExtractLocalIceParameters(string sdp)
        {
            if (string.IsNullOrEmpty(sdp))
            {
                return;
            }

            foreach (var line in sdp.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("a=ice-ufrag:"))
                {
                    localIceUfrag = line.Substring("a=ice-ufrag:".Length).Trim();
                }
                else if (line.StartsWith("a=ice-pwd:"))
                {
                    localIcePwd = line.Substring("a=ice-pwd:".Length).Trim();
                }
            }
        }

        private string BuildIceFragment(string candidateLine)
        {
            var sb = new StringBuilder();

            if (!string.IsNullOrEmpty(localIceUfrag))
            {
                sb.Append("a=ice-ufrag:");
                sb.Append(localIceUfrag);
                sb.Append("\r\n");
            }

            if (!string.IsNullOrEmpty(localIcePwd))
            {
                sb.Append("a=ice-pwd:");
                sb.Append(localIcePwd);
                sb.Append("\r\n");
            }

            if (!string.IsNullOrEmpty(candidateLine))
            {
                sb.Append("a=");
                sb.Append(candidateLine);
                sb.Append("\r\n");
            }
            else
            {
                sb.Append("a=end-of-candidates\r\n");
            }

            return sb.ToString();
        }

        private string ResolveWhepResourceUrl(string locationHeader)
        {
            if (string.IsNullOrEmpty(locationHeader))
            {
                return null;
            }

            Uri baseUri = null;
            Uri.TryCreate(webrtcUrl, UriKind.Absolute, out baseUri);

            Uri absoluteUri;
            if (Uri.TryCreate(locationHeader, UriKind.Absolute, out absoluteUri))
            {
                if (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps)
                {
                    return absoluteUri.ToString();
                }

                if (absoluteUri.Scheme == Uri.UriSchemeFile && baseUri != null)
                {
                    var combined = new Uri(baseUri, absoluteUri.AbsolutePath);
                    Debug.Log($"ℹ️ WHEP Location header used file:// scheme, resolved to {combined}");
                    return combined.ToString();
                }
            }

            if (baseUri != null)
            {
                var resolved = new Uri(baseUri, absoluteUri != null ? absoluteUri.AbsolutePath : locationHeader);
                return resolved.ToString();
            }

            return null;
        }

        private void QueueIceFragment(string fragment)
        {
            if (string.IsNullOrEmpty(fragment))
            {
                return;
            }

            pendingIceFragments.Enqueue(fragment);
            TrySendPendingIceFragments();
        }

        private void TrySendPendingIceFragments()
        {
            if (isSendingIceFragment || string.IsNullOrEmpty(whepResourceUrl) || pendingIceFragments.Count == 0)
            {
                return;
            }

            isSendingIceFragment = true;
            iceSendCoroutine = StartCoroutine(SendIceFragments());
        }

        private IEnumerator SendIceFragments()
        {
            while (pendingIceFragments.Count > 0 && !string.IsNullOrEmpty(whepResourceUrl))
            {
                var fragment = pendingIceFragments.Dequeue();
                yield return SendIcePatchToServer(whepResourceUrl, fragment);
            }

            isSendingIceFragment = false;
            iceSendCoroutine = null;
        }

        private IEnumerator SendIcePatchToServer(string resourceUrl, string fragment)
        {
            var data = Encoding.UTF8.GetBytes(fragment);
            var request = new UnityEngine.Networking.UnityWebRequest(resourceUrl, "PATCH");
            request.method = "PATCH";
            request.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(data);
            request.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/trickle-ice-sdpfrag");

            using (request)
            {
                yield return request.SendWebRequest();

                if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"❌ Error sending ICE candidate: {request.error} (Code: {request.responseCode})");
                }
                else
                {
                    Debug.Log("✅ ICE candidate sent to WHEP server");
                }
            }
        }

        private IEnumerator SendDeleteToServer(string resourceUrl)
        {
            var request = UnityEngine.Networking.UnityWebRequest.Delete(resourceUrl);

            using (request)
            {
                yield return request.SendWebRequest();

                if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"⚠️ Error sending DELETE to WHEP server: {request.error} (Code: {request.responseCode})");
                }
                else
                {
                    Debug.Log("🧹 WHEP resource released via DELETE");
                }
            }
        }

        /// <summary>
        /// Ejecuta una corutina incluso si el GameObject está desactivado,
        /// delegando en WebRTCManager cuando sea necesario.
        /// </summary>
        private void StartCoroutineSafe(IEnumerator routine)
        {
            if (routine == null)
            {
                return;
            }

            if (isActiveAndEnabled && gameObject.activeInHierarchy)
            {
                StartCoroutine(routine);
            }
            else
            {
                WebRTCManager.RunDetachedCoroutine(routine);
            }
        }
    }
}
