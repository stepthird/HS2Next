// The command context a plugin's command handler receives: the dispatcher's own, except that Frames is the plugin's view
// (IPluginContext.Frames) and an AfterReply action is dropped once the plugin leaves loaded and otherwise runs as the
// plugin's code. A deferred reply is the dispatcher's: the plugin completes the replies it owes in Unload.
using System;
using System.Threading;
using HS2Next.Api.Bridge;

namespace HS2Next.App.Plugins
{
    internal sealed class PluginCommandContext : ICommandContext
    {
        readonly ICommandContext inner;
        readonly PluginFrames frames;

        public PluginCommandContext(ICommandContext inner, PluginFrames frames)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            this.frames = frames ?? throw new ArgumentNullException(nameof(frames));
        }

        public string Command => inner.Command;
        public CommandSpec Spec => inner.Spec;
        public ICommandArgs Args => inner.Args;
        public string RequestId => inner.RequestId;
        public int WaitFrames => inner.WaitFrames;
        public double TimeoutSec => inner.TimeoutSec;
        public bool Strict => inner.Strict;
        public bool Undo => inner.Undo;
        public IBatchScope Batch => inner.Batch;
        public IBridgeFrames Frames => frames;
        public IBridgeReadiness Readiness => inner.Readiness;
        public IOutputRoot Output => inner.Output;
        public CancellationToken Cancelled => inner.Cancelled;
        public void Warn(string message) => inner.Warn(message);

        public void AfterReply(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            inner.AfterReply(frames.Own(action));
        }

        public IDeferredReply Defer() => inner.Defer();
        public bool IsDeferred => inner.IsDeferred;
    }
}
