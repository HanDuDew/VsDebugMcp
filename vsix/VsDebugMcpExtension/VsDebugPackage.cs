using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using VsDebugMcpExtension.CommandServer;
using VsDebugMcpExtension.Debugging;
using VsDebugMcpExtension.Logging;
using Task = System.Threading.Tasks.Task;

namespace VsDebugMcpExtension;

[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[InstalledProductRegistration("VS Debug MCP", "Local named-pipe debugger command server for MCP clients.", "0.1.0")]
[ProvideAutoLoad(VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]
[ProvideAutoLoad(VSConstants.UICONTEXT.SolutionExists_string, PackageAutoLoadFlags.BackgroundLoad)]
[Guid(PackageGuidString)]
public sealed class VsDebugPackage : AsyncPackage
{
    public const string PackageGuidString = "a88da208-a75d-4384-b59b-2d819f1a71b7";

    private NamedPipeCommandServer? _server;

    protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        var logger = new ExtensionLogger(this);
        var debuggerService = new VsDebuggerService(this, logger);
        var dispatcher = new RequestDispatcher(debuggerService, logger);

        _server = new NamedPipeCommandServer("vs-debug-mcp", dispatcher, logger);
        _server.Start();
        logger.Info("VS Debug MCP named-pipe server started on \\\\.\\pipe\\vs-debug-mcp.");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _server?.Dispose();
        }

        base.Dispose(disposing);
    }
}
