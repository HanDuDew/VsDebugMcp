using System;
using Microsoft.VisualStudio.Shell;

namespace VsDebugMcpExtension.Logging;

internal sealed class ExtensionLogger
{
    private const string Source = "VS Debug MCP";
    private readonly IServiceProvider _serviceProvider;

    public ExtensionLogger(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public void Info(string message)
    {
        ActivityLog.TryLogInformation(Source, message);
    }

    public void Error(string message, Exception exception)
    {
        ActivityLog.TryLogError(Source, $"{message} {exception}");
    }
}
