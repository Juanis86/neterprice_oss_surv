namespace Nexus.UI.Core
{
    public interface IHealthConsumer
    {
        void OnHealthReceived(global::Nexus.V1.Health health);
    }
}

