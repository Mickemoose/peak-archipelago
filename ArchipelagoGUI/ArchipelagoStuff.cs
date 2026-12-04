using System;
using BepInEx.Logging;
using UnityEngine;
using Archipelago.MultiClient.Net.Enums;
using Photon.Pun;

namespace Peak.AP
{
    public class ArchipelagoNotificationManager
    {
        private readonly ManualLogSource _log;
        private readonly string _localSlotName;
        private PlayerConnectionLog _connectionLog;
        private PhotonView _photonView;
        private readonly RingDeltaDisplay _ringDisplay = new RingDeltaDisplay();
        private RingTotals _ringBroadcast;
        private float _nextRingBroadcast;
        private readonly LinkNotices _trapNotices = new LinkNotices();
        private readonly LinkNotices _damageNotices = new LinkNotices();
        private readonly LinkNotices _knockbackNotices = new LinkNotices();

        private sealed class LinkNotices
        {
            private float _next;
            private string _latest;
            private int _count;
            private bool _varied;
            public bool Pending => _count > 0;

            public string Add(string message, float now)
            {
                if (_count == 0 && now >= _next)
                {
                    _next = now + 1f;
                    return message;
                }
                if (_count > 0 && _latest != message) _varied = true;
                _latest = message;
                _count++;
                return Flush(now);
            }

            public string Flush(float now)
            {
                if (!Pending || now < _next) return null;
                string message = _latest;
                if (_count > 1) message += _varied ? $" (latest of {_count})" : $" (×{_count})";
                Clear();
                _next = now + 1f;
                return message;
            }

            public void Clear()
            {
                _next = 0f;
                _latest = null;
                _count = 0;
                _varied = false;
            }
        }

        // Color for the local player's slot name
        private readonly Color _mySlotColor = new Color(0.7f, 0.4f, 1f);

        public ArchipelagoNotificationManager(ManualLogSource log, string localSlotName)
        {
            _log = log;
            _localSlotName = localSlotName;
        }

        /// <summary>
        /// Set the PhotonView for broadcasting notifications
        /// </summary>
        public void SetPhotonView(PhotonView photonView)
        {
            _photonView = photonView;
        }

        /// <summary>
        /// Find and cache the PlayerConnectionLog component
        /// </summary>
        private void FindConnectionLog()
        {
            if (_connectionLog == null)
            {
                _connectionLog = UnityEngine.Object.FindFirstObjectByType<PlayerConnectionLog>();
                if (_connectionLog != null)
                {
                    _log.LogInfo("[PeakPelago] Found PlayerConnectionLog for notifications");
                }
            }
        }

        /// <summary>
        /// Get the color for an item based on its classification
        /// </summary>
        private Color GetColorForClassification(ItemFlags classification)
        {
            switch (classification)
            {
                case ItemFlags.Advancement:
                    return new Color(0.69f, 0.01f, 0.76f);

                case ItemFlags.NeverExclude:
                    return new Color(0f, 0.32f, 1f);

                case ItemFlags.Trap:
                    return new Color(0.92f, 0.47f, 0f);

                case ItemFlags.None:
                default:
                    return new Color(0.7f, 0.7f, 0.7f);
            }
        }

        /// <summary>
        /// Create a color tag for TextMeshPro
        /// </summary>
        private string GetColorTag(Color c)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">";
        }

        /// <summary>
        /// Display a notification when an item is sent (LOCAL ONLY - use ShowItemNotificationBroadcast for multiplayer)
        /// Format: "fromName sent itemName to toName"
        /// </summary>
        private void ShowItemNotificationLocal(string fromName, string toName, string itemName, ItemFlags classification)
        {
            try
            {
                FindConnectionLog();

                if (_connectionLog == null)
                {
                    _log.LogDebug("[PeakPelago] PlayerConnectionLog not found, cannot display notification");
                    return;
                }

                // Determine colors for player names
                bool fromIsMe = fromName.Equals(_localSlotName, StringComparison.OrdinalIgnoreCase);
                bool toIsMe = toName.Equals(_localSlotName, StringComparison.OrdinalIgnoreCase);

                Color fromColor = fromIsMe ? _mySlotColor : _connectionLog.userColor;
                Color toColor = toIsMe ? _mySlotColor : _connectionLog.userColor;
                Color itemColor = GetColorForClassification(classification);

                // Build the message: "fromName sent itemName to toName"
                string fromTag = GetColorTag(fromColor);
                string toTag = GetColorTag(toColor);
                string itemTag = GetColorTag(itemColor);

                string message = $"{fromTag}{fromName}</color> sent {itemTag}{itemName}</color> to {toTag}{toName}</color>";

                _connectionLog.AddMessage(message);

                // Play sound only if receiving an item (not sending)
                if (toIsMe && _connectionLog.sfxJoin != null)
                {
                    _connectionLog.sfxJoin.Play();
                }

                _log.LogDebug($"[PeakPelago] Displayed notification: {fromName} -> {itemName} -> {toName}");
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error displaying item notification: " + ex.Message);
            }
        }

        /// <summary>
        /// Broadcast item notification to all clients
        /// </summary>
        public void ShowItemNotification(string fromName, string toName, string itemName, ItemFlags classification)
        {
            try
            {
                if (_photonView != null && PhotonNetwork.IsConnected)
                {
                    _photonView.RPC("ShowItemNotificationRPC", RpcTarget.All, fromName, toName, itemName, (int)classification);
                }
                else
                {
                    ShowItemNotificationLocal(fromName, toName, itemName, classification);
                }
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error broadcasting item notification: " + ex.Message);
            }
        }

        /// <summary>
        /// RPC receiver for item notifications (called by PeakArchipelagoPlugin)
        /// </summary>
        public void ReceiveItemNotificationRPC(string fromName, string toName, string itemName, int classificationInt)
        {
            ItemFlags classification = (ItemFlags)classificationInt;
            ShowItemNotificationLocal(fromName, toName, itemName, classification);
        }

        /// <summary>
        /// Display a message without player names (LOCAL ONLY)
        /// </summary>
        private void ShowSimpleMessageLocal(string message)
        {
            try
            {
                FindConnectionLog();

                if (_connectionLog == null)
                {
                    _log.LogDebug("[PeakPelago] PlayerConnectionLog not found, cannot display message");
                    return;
                }

                // Use joined color (green) for positive messages
                string colorTag = GetColorTag(_connectionLog.joinedColor);
                string formattedMessage = colorTag + message + "</color>";

                _connectionLog.AddMessage(formattedMessage);

                _log.LogDebug($"[PeakPelago] Displayed message: {message}");
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error displaying simple message: " + ex.Message);
            }
        }

        /// <summary>
        /// Broadcast simple message to all clients
        /// </summary>
        public void ShowSimpleMessage(string message)
        {
            try
            {
                if (_photonView != null && PhotonNetwork.IsConnected)
                {
                    _photonView.RPC("ShowSimpleMessageRPC", RpcTarget.All, message);
                }
                else
                {
                    ShowSimpleMessageLocal(message);
                }
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error broadcasting simple message: " + ex.Message);
            }
        }

        /// <summary>
        /// RPC receiver for simple messages
        /// </summary>
        public void ReceiveSimpleMessageRPC(string message)
        {
            ShowSimpleMessageLocal(message);
        }

        private void ShowWarningMessageLocal(string message)
        {
            try
            {
                FindConnectionLog();

                if (_connectionLog == null) return;

                string colorTag = GetColorTag(_connectionLog.leftColor);
                string formattedMessage = colorTag + message + "</color>";

                _connectionLog.AddMessage(formattedMessage);
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error displaying warning message: " + ex.Message);
            }
        }

        public void ShowWarningMessage(string message)
        {
            try
            {
                if (_photonView != null && PhotonNetwork.IsConnected)
                {
                    _photonView.RPC("ShowWarningMessageRPC", RpcTarget.All, message);
                }
                else
                {
                    ShowWarningMessageLocal(message);
                }
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error broadcasting warning message: " + ex.Message);
            }
        }

        public void ReceiveWarningMessageRPC(string message)
        {
            ShowWarningMessageLocal(message);
        }

        private void ShowColoredMessageLocal(string message, Color color)
        {
            try
            {
                FindConnectionLog();

                if (_connectionLog == null) return;

                string colorTag = GetColorTag(color);
                string formattedMessage = colorTag + message + "</color>";

                _connectionLog.AddMessage(formattedMessage);
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error displaying colored message: " + ex.Message);
            }
        }

        public void ShowColoredMessage(string message, Color color)
        {
            try
            {
                if (_photonView != null && PhotonNetwork.IsConnected)
                {
                    _photonView.RPC("ShowColoredMessageRPC", RpcTarget.All, message, color.r, color.g, color.b);
                }
                else
                {
                    ShowColoredMessageLocal(message, color);
                }
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error broadcasting colored message: " + ex.Message);
            }
        }

        public void ReceiveColoredMessageRPC(string message, float r, float g, float b)
        {
            ShowColoredMessageLocal(message, new Color(r, g, b));
        }

        private void ShowHeroTitleLocal(string message)
        {
            try
            {
                if (GUIManager.instance != null)
                {
                    GUIManager.instance.SetHeroTitle(message, null);
                }
                else
                {
                    _log.LogWarning("[PeakPelago] Cannot show hero title - GUIManager not found");
                }
            }
            catch (Exception ex)
            {
                _log.LogError($"[PeakPelago] Error showing hero title: {ex.Message}");
            }
        }

        public void ShowHeroTitle(string message)
        {
            try
            {
                if (_photonView != null && PhotonNetwork.IsConnected)
                {
                    _photonView.RPC("ShowHeroTitleRPC", RpcTarget.All, message);
                }
                else
                {
                    ShowHeroTitleLocal(message);
                }
            }
            catch (Exception ex)
            {
                _log.LogError($"[PeakPelago] Error broadcasting hero title: {ex.Message}");
            }
        }

        public void ReceiveHeroTitleRPC(string message)
        {
            ShowHeroTitleLocal(message);
        }

        private void ShowDeathLinkLocal(string cause, string source)
        {
            try
            {
                FindConnectionLog();
                if (_connectionLog == null) return;

                string deathTag = GetColorTag(new Color(1f, 0.2f, 0.2f));
                string sourceTag = GetColorTag(_connectionLog.userColor);
                
                string message = $"{deathTag}Death Link:</color> {source} {sourceTag}{cause}</color>";
                
                _connectionLog.AddMessage(message);

                if (_connectionLog.sfxLeave != null)
                {
                    _connectionLog.sfxLeave.Play();
                }
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error displaying death link: " + ex.Message);
            }
        }

        public void ShowDeathLink(string cause, string source)
        {
            try
            {
                if (_photonView != null && PhotonNetwork.IsConnected)
                {
                    _photonView.RPC("ShowDeathLinkRPC", RpcTarget.All, cause, source);
                }
                else
                {
                    ShowDeathLinkLocal(cause, source);
                }
            }
            catch (Exception ex)
            {
                _log.LogError("[PeakPelago] Error broadcasting death link: " + ex.Message);
            }
        }

        public void ReceiveDeathLinkRPC(string cause, string source)
        {
            ShowDeathLinkLocal(cause, source);
        }

        // Helper methods remain the same
        public void ShowGoalComplete()
        {
            ShowSimpleMessage("GOAL COMPLETE!");
        }

        public void ShowTrapLinkNotification(string message) => PublishLinkNotice(_trapNotices.Add(message, Time.unscaledTime));
        internal void ShowDamageLinkNotification(string message) => PublishLinkNotice(_damageNotices.Add(message, Time.unscaledTime));
        internal void ShowKnockbackLinkNotification(string message) => PublishLinkNotice(_knockbackNotices.Add(message, Time.unscaledTime));

        private void PublishLinkNotice(string message)
        {
            if (message != null) ShowColoredMessage(message, new Color(1f, 0.5f, 0f));
        }

        public void ShowDeathLinkSent(string message)
        {
            ShowColoredMessage(message, new Color(1f, 0.2f, 0.2f));
        }

        public void ShowBreathLinkNotification(string cause, bool sent)
        {
            string label = sent ? "Breath Link sent" : "Breath Link";
            string detail = string.IsNullOrWhiteSpace(cause) ? "Out of breath!" : cause;
            ShowColoredMessage($"{label} · {detail}", new Color(0.48f, 0.88f, 1f));
        }

        public void ShowRingDelta(int amount, bool sent)
        {
            if (amount == 0) return;
            var delta = new RingTotals();
            delta.Add(amount, sent);
            _ringDisplay.Add(delta);
            if (_photonView != null && PhotonNetwork.IsMasterClient && PhotonNetwork.CurrentRoom?.PlayerCount > 1)
                _ringBroadcast.Merge(delta);
        }

        internal void ReceiveRingTotals(RingTotals totals) => _ringDisplay.Add(totals);

        internal void ClearLinkFeedback()
        {
            _trapNotices.Clear();
            _damageNotices.Clear();
            _knockbackNotices.Clear();
            _ringBroadcast = default;
            _ringDisplay.Clear();
        }

        internal void UpdateLinkFeedback()
        {
            if (_trapNotices.Pending || _damageNotices.Pending || _knockbackNotices.Pending)
            {
                float now = Time.unscaledTime;
                PublishLinkNotice(_trapNotices.Flush(now));
                PublishLinkNotice(_damageNotices.Flush(now));
                PublishLinkNotice(_knockbackNotices.Flush(now));
            }
            _ringDisplay.Tick();
            if (!_ringBroadcast.Any || Time.unscaledTime < _nextRingBroadcast) return;
            var totals = _ringBroadcast;
            _ringBroadcast = default;
            _nextRingBroadcast = Time.unscaledTime + 0.18f;
            if (_photonView != null && PhotonNetwork.IsMasterClient && PhotonNetwork.CurrentRoom?.PlayerCount > 1)
                _photonView.RPC("RPC_RingDelta", RpcTarget.Others, totals.Gain, totals.Loss, totals.SentGain, totals.SentLoss);
        }

        public void ShowEnergyLinkNotification(string message)
        {
            ShowColoredMessage(message, new Color(0f, 1f, 0.25f));
        }

        public void ShowConnected()
        {
            ShowSimpleMessage($"Connected to Archipelago as {_localSlotName}");
        }

        public void ShowDisconnected()
        {
            ShowWarningMessage("Disconnected from Archipelago");
        }
    }
}
