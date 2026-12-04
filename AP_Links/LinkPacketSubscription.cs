using System;
using System.Collections.Generic;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.MultiClient.Net.Packets;
using Newtonsoft.Json.Linq;

namespace Peak.AP
{
    internal sealed class LinkPacketSubscription
    {
        private ArchipelagoSession _session;
        private ArchipelagoSocketHelperDelagates.PacketReceivedHandler _handler;

        public void Listen(ArchipelagoSession session, string tag, Action<Dictionary<string, JToken>> receive)
        {
            Clear();
            _session = session;
            _handler = packet =>
            {
                if (packet is BouncePacket bounce && bounce.Data != null && bounce.Tags?.Contains(tag) == true)
                    PeakArchipelagoPlugin._instance?.ReceiveLink(session, () => receive(bounce.Data));
            };
            session.Socket.PacketReceived += _handler;
        }

        public void Clear()
        {
            if (_session != null) _session.Socket.PacketReceived -= _handler;
            _session = null;
            _handler = null;
        }
    }
}
