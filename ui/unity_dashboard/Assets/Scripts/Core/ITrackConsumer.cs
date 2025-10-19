namespace Sentinel.UI.Core
{
    public interface ITrackConsumer
    {
        void OnTrackReceived(global::Sentinel.V1.Track3D track);
    }
}

