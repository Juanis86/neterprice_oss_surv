namespace Sentinel.UI.Core
{
    /// <summary>
    /// Catálogo de streams disponibles para las pantallas del dashboard.
    /// CONFIGURADO PARA BACKEND ONLINE (localhost, stack docker).
    /// </summary>
    public static class StreamDemoCatalog
    {
        public static bool UseWebRTCStreaming { get; set; } = false;

        public readonly struct StreamSource
        {
            public StreamSource(string cameraId, string displayName, string streamPath, string snapshotCamId)
            {
                CameraId = cameraId;
                DisplayName = displayName;
                StreamPath = streamPath;
                SnapshotCamId = snapshotCamId;
            }

            public string CameraId { get; }
            public string DisplayName { get; }
            public string StreamPath { get; }
            public string SnapshotCamId { get; }

            // URLs del backend (MediaMTX + Video Compositor Service)
            public string RtspUrl => $"{MEDIAMTX_RTSP}/{StreamPath}";
            public string WebRtcUrl => $"{MEDIAMTX_WEBRTC}/{StreamPath}/whep";
            public string SnapshotUrl => $"{SNAPSHOT_SERVICE}/snapshot?cam={SnapshotCamId}";
            public string CompositorUrl => $"{COMPOSITOR_SERVICE}/frame/{CameraId}";

            public string PreferredVideoUrl => UseWebRTCStreaming ? WebRtcUrl : CompositorUrl;
        }

        // ✅ Streams REALES del backend
        public static readonly StreamSource[] Sources = new[]
        {
            new StreamSource(
                cameraId: "cam_01",
                displayName: "Cámara 1 (test_stream)",
                streamPath: "test_stream",
                snapshotCamId: "cam01"
            ),
            new StreamSource(
                cameraId: "cam_02",
                displayName: "Cámara 2 (loop)",
                streamPath: "test_stream",
                snapshotCamId: "cam02"
            ),
            new StreamSource(
                cameraId: "cam_03",
                displayName: "Cámara 3 (loop)",
                streamPath: "test_stream",
                snapshotCamId: "cam03"
            ),
            new StreamSource(
                cameraId: "cam_04",
                displayName: "Cámara 4 (loop)",
                streamPath: "test_stream",
                snapshotCamId: "cam04"
            )
        };

        // URLs de servicios backend
        public const string NATS_WS_URL = "ws://localhost:8765/ws";
        public const string NATS_NATIVE_URL = "nats://localhost:4222";
        public const string SNAPSHOT_SERVICE = "http://localhost:9090";
        public const string COMPOSITOR_SERVICE = "http://localhost:8081";
        public const string MEDIAMTX_RTSP = "rtsp://localhost:8554";
        public const string MEDIAMTX_WEBRTC = "http://localhost:8889";
    }
}
