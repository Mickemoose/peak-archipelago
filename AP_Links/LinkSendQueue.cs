using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net;
using BepInEx.Logging;

namespace Peak.AP
{
    internal sealed class LinkSendQueue
    {
        private readonly ArchipelagoSession _session;
        private readonly Action<Action> _onMainThread;
        private readonly ManualLogSource _log;
        private readonly Queue<Action> _pending = new Queue<Action>();
        private bool _running;
        private volatile bool _stopped;

        public LinkSendQueue(ArchipelagoSession session, Action<Action> onMainThread, ManualLogSource log)
        {
            _session = session;
            _onMainThread = onMainThread;
            _log = log;
        }

        public bool Enqueue(ArchipelagoSession session, string name, Action send, Action sent, Action failed)
        {
            if (!ReferenceEquals(_session, session) || !_session.Socket.Connected) return false;
            lock (_pending)
            {
                if (_stopped) return false;
                _pending.Enqueue(() =>
                {
                    try
                    {
                        send();
                        Complete(sent);
                    }
                    catch (Exception ex)
                    {
                        _log.LogWarning($"[PeakPelago] Failed to send {name}: {ex.Message}");
                        Complete(failed);
                    }
                });
                if (!_running)
                {
                    _running = true;
                    Task.Run(Drain);
                }
                return true;
            }
        }

        public void Complete(Action action)
        {
            if (action == null || _stopped) return;
            _onMainThread(() =>
            {
                if (!_stopped) action();
            });
        }

        public bool Owns(ArchipelagoSession session) => !_stopped && ReferenceEquals(_session, session);

        public void Stop()
        {
            lock (_pending)
            {
                _stopped = true;
                _pending.Clear();
            }
        }

        private void Drain()
        {
            while (true)
            {
                Action next;
                lock (_pending)
                {
                    if (_pending.Count == 0)
                    {
                        _running = false;
                        return;
                    }
                    next = _pending.Dequeue();
                }
                if (!_stopped) next();
            }
        }
    }
}
