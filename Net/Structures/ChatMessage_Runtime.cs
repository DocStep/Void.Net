using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class ChatMessage_Runtime {
    internal ChatMessage_Runtime (/*ChatMessage_SourceType sourceType, */string message) {
        //this.sourceType = sourceType;
        this.message = message;
        timestamp = NetConfig.currectTimeLong;
    }

    //internal ChatMessage_SourceType sourceType;
    internal string message;
    internal long timestamp;

}
