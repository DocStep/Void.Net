using System;
using VoidNet;

namespace AvaloniaUI;


/// Personal colour resolution shared by avatars and message headers.
/// Every account keeps its own configured colours; default colours are
/// neutral so each user can pick their own personalisation.
public static class UserColors {
    public const string DefaultUserColor = "DarkGray";
    public const string DefaultMessageColor = "MediumPurple";

    public static bool IsSelf (ClientInfo? info) {
        if (info is null) return false;
        NetClient? client = NetClient.instance;
        if (client is null) return false;

        ClientInfo? self = client.SelfInfo;
        if (self is not null) {
            if (self.guid != Guid.Empty && info.guid != Guid.Empty)
                return self.guid == info.guid;
            if (!string.IsNullOrEmpty(self.login))
                return string.Equals(self.login, info.login, StringComparison.OrdinalIgnoreCase);
        }

        return !string.IsNullOrEmpty(client.Config?.login) &&
               string.Equals(client.Config.login, info.login, StringComparison.OrdinalIgnoreCase);
    }

    static string Resolve (string? configured, string fallback) =>
        string.IsNullOrWhiteSpace(configured) ? fallback : configured;

    /// Avatar / personal colour (ClientInfo.colorUser).
    public static string UserColor (ClientInfo? info, string fallback) =>
        Resolve(info?.colorUser, fallback);

    /// Name colour in messages (ClientInfo.colorChat).
    public static string MessageColor (ClientInfo? info, string fallback) =>
        Resolve(info?.colorChat, fallback);
}
