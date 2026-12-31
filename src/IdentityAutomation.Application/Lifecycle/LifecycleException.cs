namespace IdentityAutomation.Application.Lifecycle;

public sealed class LifecycleException : Exception
{
    public LifecycleException(string message) : base(message)
    {
    }
}
