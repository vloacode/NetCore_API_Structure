using System.Net;
using System.Net.Sockets;

namespace KitApi.Application.Common;

/// <summary>Clave de rate limiting de un cliente sin sesión (standards/09).</summary>
public static class ClientIpPartition
{
    /// <summary>
    /// IPv4: la dirección completa. IPv6: el bloque /64, porque un solo cliente suele recibir un /64 entero
    /// y podría cambiar de dirección en cada petición para evitar el límite.
    /// </summary>
    public static string GetKey(IPAddress? address)
    {
        if (address is null)
            return "unknown";
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address.ToString();

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }
}
