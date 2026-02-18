using System.Net;
using System.Net.Sockets;

namespace VoidNet;

internal static class NetConfig {
    //internal const char messageSeparator = '\u001F';
    internal const char messageSeparator = '|';

    internal static int port = 7777;
    internal static int portBroadcaster = 7778;


    internal static bool isValidIPv4 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetwork;
    }
    internal static bool isValidIPv6 (string input) {
        if (!IPAddress.TryParse(input, out IPAddress address)) return false;
        return address.AddressFamily == AddressFamily.InterNetworkV6;
    }



    internal static bool isValidPassword (string input) {
        input = input.Trim();
        if (input.Length < 4) return false;

        return true;
    }



}