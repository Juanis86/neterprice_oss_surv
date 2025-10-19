namespace Nexus.UI.Core
{
    public interface IAlertConsumer
    {
        void OnAlertReceived(global::Nexus.V1.Alert alert);
    }
}

