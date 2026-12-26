using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CamVeriq.Core.Discovery;

public sealed record LocalSubnet(IPAddress Address, int PrefixLength)
{
    public bool Contains(IPAddress candidate)
    {
        if (Address.AddressFamily != AddressFamily.InterNetwork || !IsPrivateV4(candidate) ||
            PrefixLength is < 1 or > 32 || Address.Equals(candidate))
            return false;

        byte[] local = Address.GetAddressBytes();
        byte[] remote = candidate.GetAddressBytes();
        int remaining = PrefixLength;
        for (int i = 0; i < local.Length && remaining > 0; i++, remaining -= 8)
        {
            int mask = 255 << Math.Max(0, 8 - remaining) & 255;
            if ((local[i] & mask) != (remote[i] & mask))
                return false;
        }
        // RFC 3021 point-to-point links may use both addresses in a /31.
        if (PrefixLength >= 31)
            return true;

        uint endpoint = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(remote);
        uint hostMask = uint.MaxValue >> PrefixLength;
        uint host = endpoint & hostMask;
        return host != 0 && host != hostMask;
    }

    public static bool IsPrivateV4(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;
        byte[] b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) ||
            (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
    }

    public static IReadOnlyList<LocalSubnet> Active()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(nic => nic.OperationalStatus == OperationalStatus.Up &&
                nic.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211
                or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx)
            .SelectMany(nic => nic.GetIPProperties().UnicastAddresses)
            .Where(address => IsPrivateV4(address.Address) && address.PrefixLength is >= 1 and <= 32)
            .Select(address => new LocalSubnet(address.Address, address.PrefixLength))
            .Distinct()
            .Take(4)
            .ToArray();
    }
}
