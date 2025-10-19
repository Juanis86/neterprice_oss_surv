namespace Sentinel.UI.Core
{
    public interface IHealthConsumer
    {
        void OnHealthReceived(global::Sentinel.V1.Health health);
    }
}

