using System;
using System.Collections.Generic;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Packets;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json.Linq;

namespace Peak.AP
{
    public abstract class RingLinkServiceBase
    {
        protected readonly ManualLogSource _log;
        protected ArchipelagoSession _session;
        private readonly LinkPacketSubscription _packets = new LinkPacketSubscription();
        protected bool _isEnabled;
        protected int _connectionId;
        protected Harmony _harmony;
        protected ArchipelagoNotificationManager _notifications;

        protected abstract string Tag { get; }
        protected abstract string DisplayName { get; }
        protected abstract string HarmonyId { get; }
        protected abstract string SendRpcName { get; }

        protected abstract void ApplyHarmonyPatches();
        protected abstract void SetPatchInstance();
        protected abstract void ClearPatchInstance();
        protected virtual void ApplyRingLinkEffect(int amount)
        {
            float change = amount / 100f;
            foreach (var character in Character.AllCharacters)
            {
                if (character == null || !character.gameObject.activeInHierarchy || character.data.dead) continue;
                var data = character.data;
                if (change >= 0f)
                {
                    data.extraStamina = UnityEngine.Mathf.Clamp01(data.extraStamina + change);
                }
                else
                {
                    float fromExtra = UnityEngine.Mathf.Min(data.extraStamina, -change);
                    data.extraStamina = UnityEngine.Mathf.Clamp01(data.extraStamina - fromExtra);
                    data.currentStamina = UnityEngine.Mathf.Max(0f, data.currentStamina + (change + fromExtra));
                }
            }
        }

        protected RingLinkServiceBase(ManualLogSource log, ArchipelagoNotificationManager notifications)
        {
            _log = log;
            _connectionId = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            _notifications = notifications;
        }

        public void Initialize(ArchipelagoSession session, bool enabled)
        {
            _packets.Clear();
            _session = session;
            _isEnabled = enabled;

            if (_isEnabled)
            {
                if (_harmony == null)
                {
                    _harmony = new Harmony(HarmonyId);
                    ApplyHarmonyPatches();
                }
                SetPatchInstance();

                if (_session != null)
                {
                    _packets.Listen(session, Tag, HandleReceived);
                    _log.LogInfo($"[PeakPelago] {DisplayName} service initialized with session (Connection ID: {_connectionId})");
                }
                else
                {
                    _log.LogInfo($"[PeakPelago] {DisplayName} service enabled for client (no session, effects only)");
                }
            }
        }

        public void SetEnabled(bool enabled)
        {
            _isEnabled = enabled;
            _log.LogInfo($"[PeakPelago] {DisplayName} {(enabled ? "enabled" : "disabled")}");
        }

        protected void SendRingLinkInternal(int amount)
        {
            if (!_isEnabled) return;

            if (_session == null)
            {
                try
                {
                    var plugin = PeakArchipelagoPlugin._instance;
                    if (plugin != null && plugin.PhotonView != null && Photon.Pun.PhotonNetwork.IsConnected)
                    {
                        plugin.PhotonView.RPC(SendRpcName, Photon.Pun.RpcTarget.MasterClient, amount);
                        string ringType = amount > 0 ? "positive" : "negative";
                        _log.LogInfo($"[PeakPelago] Client forwarded {DisplayName} to host: {amount} rings ({ringType})");
                    }
                }
                catch (Exception ex)
                {
                    _log.LogError($"[PeakPelago] Failed to forward {DisplayName} to host: {ex.Message}");
                }
                return;
            }

            try
            {
                var ringLinkData = new Dictionary<string, JToken>
                {
                    { "time", JToken.FromObject(DateTimeOffset.UtcNow.ToUnixTimeSeconds()) },
                    { "source", JToken.FromObject(_connectionId) },
                    { "amount", JToken.FromObject(amount) }
                };

                var bouncePacket = new BouncePacket
                {
                    Tags = new List<string> { Tag },
                    Data = ringLinkData
                };

                PeakArchipelagoPlugin._instance.QueueLinkPacket(_session, bouncePacket, () => _notifications.ShowRingDelta(amount, true));
            }
            catch (Exception ex)
            {
                _log.LogError($"[PeakPelago] Failed to send Ring Link: {ex.Message}");
            }
        }


        private void HandleReceived(Dictionary<string, JToken> data)
        {
            if (!_isEnabled) return;
            try
            {
                string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                if (!currentScene.StartsWith("Level_"))
                {
                    return;
                }

                if (data.ContainsKey("source"))
                {
                    int source = data["source"].ToObject<int>();
                    if (source == _connectionId)
                    {
                        _log.LogDebug($"[PeakPelago] Ignoring own {DisplayName}");
                        return;
                    }
                }

                if (data.ContainsKey("amount"))
                {
                    int amount = data["amount"].ToObject<int>();
                    ApplyRingLinkEffect(amount);
                    _notifications.ShowRingDelta(amount, false);
                }
            }
            catch (Exception ex)
            {
                _log.LogError($"[PeakPelago] Failed to handle {DisplayName}: {ex.Message}");
            }
        }

        public void Cleanup()
        {
            _packets.Clear();

            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
                _harmony = null;
            }

            ClearPatchInstance();

            _session = null;
            _isEnabled = false;
        }
    }
}
