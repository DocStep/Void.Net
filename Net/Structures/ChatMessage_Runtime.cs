using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class ChatMessage_Runtime {
    internal ChatMessage_Runtime (string message, Guid? chatGuid) {
        this.chatGuid = chatGuid;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }

    internal Guid? chatGuid;
    internal string message;
    internal long timestamp;

}
