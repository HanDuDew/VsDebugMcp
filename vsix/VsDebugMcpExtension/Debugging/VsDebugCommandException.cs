using System;

namespace VsDebugMcpExtension.Debugging;

internal sealed class VsDebugCommandException : Exception
{
    public string Code { get; }

    public VsDebugCommandException(string code, string message) : base(message)
    {
        Code = code;
    }
}
