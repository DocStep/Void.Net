using System;
using System.Collections.Generic;

namespace VoidNet;


/// <summary>
/// Merges duplicate accounts that share the same login name. Duplicates can
/// appear when two peers independently created or registered the same account
/// and later synced their local login stores. The first entry is kept as the
/// canonical account and the later entries are folded into it; every room and
/// message reference to a removed account guid is remapped to the kept guid.
/// </summary>
public static class LoginMerge {
    /// <summary>
    /// Deduplicates <paramref name="logins"/> in place and returns a map of
    /// removed account guid -> canonical account guid (only when the guids differ).
    /// </summary>
    public static Dictionary<Guid, Guid> Deduplicate (List<ClientInfo> logins) {
        Dictionary<Guid, Guid> aliases = new Dictionary<Guid, Guid>();
        if (logins is null) return aliases;

        Dictionary<string, ClientInfo> byLogin = new Dictionary<string, ClientInfo>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < logins.Count; i++) {
            ClientInfo info = logins[i];
            if (info is null) {
                logins.RemoveAt(i--);
                continue;
            }
            if (string.IsNullOrWhiteSpace(info.login)) continue;
            string login = info.login.Trim();

            if (byLogin.TryGetValue(login, out ClientInfo kept)) {
                if (kept.guid == Guid.Empty) kept.guid = info.guid;
                if (info.guid != Guid.Empty && kept.guid != Guid.Empty && info.guid != kept.guid)
                    aliases[info.guid] = kept.guid;

                /// The most recently changed record carries the current
                /// password/profile; older duplicates only contribute non-empty
                /// fields. The canonical entry keeps its guid and position.
                if (info.timestampLastChange > kept.timestampLastChange) {
                    if (!string.IsNullOrEmpty(info.name)) kept.name = info.name;
                    if (!string.IsNullOrEmpty(info.avatar)) kept.avatar = info.avatar;
                    if (!string.IsNullOrEmpty(info.colorUser)) kept.colorUser = info.colorUser;
                    if (!string.IsNullOrEmpty(info.colorChat)) kept.colorChat = info.colorChat;
                    if (!string.IsNullOrEmpty(info.hash)) kept.hash = info.hash;
                    if (!string.IsNullOrEmpty(info.salt)) kept.salt = info.salt;
                    if (info.hashIterations > 0) kept.hashIterations = info.hashIterations;
                    kept.timestampLastChange = info.timestampLastChange;
                } else {
                    if (string.IsNullOrEmpty(kept.name)) kept.name = info.name;
                    if (string.IsNullOrEmpty(kept.avatar)) kept.avatar = info.avatar;
                    if (string.IsNullOrEmpty(kept.hash) && !string.IsNullOrEmpty(info.hash)) {
                        kept.hash = info.hash;
                        kept.salt = info.salt;
                        kept.hashIterations = info.hashIterations;
                    }
                }

                logins.RemoveAt(i--);
                continue;
            }

            byLogin[login] = info;
        }
        return aliases;
    }

    /// <summary> Remaps a single message's author to its canonical account. </summary>
    public static bool RemapMessage (Chat_Message message, Dictionary<Guid, Guid> aliases) {
        if (message is null || aliases is null || aliases.Count == 0) return false;

        if (message is Packet_Chat_Server chat) {
            if (aliases.TryGetValue(chat.userGuid, out Guid mapped) && mapped != chat.userGuid) {
                chat.userGuid = mapped;
                return true;
            }
        } else if (message is Packet_File_Server file) {
            if (aliases.TryGetValue(file.userGuid, out Guid mapped) && mapped != file.userGuid) {
                file.userGuid = mapped;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Remaps a room's members and message authors to canonical accounts.
    /// Returns true when anything changed, so callers can persist/broadcast it.
    /// </summary>
    public static bool RemapRoom (Room room, Dictionary<Guid, Guid> aliases) {
        if (room is null || aliases is null || aliases.Count == 0) return false;

        bool changed = false;
        room.MemberGuids ??= new List<Guid>();
        for (int i = 0; i < room.MemberGuids.Count; i++) {
            Guid member = room.MemberGuids[i];
            if (!aliases.TryGetValue(member, out Guid mapped) || mapped == member) continue;
            room.MemberGuids[i] = mapped;
            changed = true;
        }
        if (changed) {
            for (int i = room.MemberGuids.Count - 1; i >= 0; i--) {
                Guid member = room.MemberGuids[i];
                if (room.MemberGuids.IndexOf(member) != i)
                    room.MemberGuids.RemoveAt(i);
            }
        }

        if (room.Messages is not null) {
            for (int i = 0; i < room.Messages.Count; i++) {
                if (RemapMessage(room.Messages[i], aliases)) changed = true;
            }
        }
        return changed;
    }
}
