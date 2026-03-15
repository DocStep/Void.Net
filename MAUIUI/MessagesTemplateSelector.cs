using System;
using VoidNet;

namespace MAUI;


public class MessagesTemplateSelector : DataTemplateSelector {

    public DataTemplate Message_Template { get; set; }
    public DataTemplate Message_Timestamp_Template { get; set; }
    public DataTemplate Message_Server_Template { get; set; }


    protected override DataTemplate OnSelectTemplate (object item, BindableObject container) {
        if (item is Packet_Chat_Server) {
            return Message_Template;
        } else if (item is Chat_Message_TimeStamp) {
            return Message_Timestamp_Template;
        } else if (item is Chat_Message) {
            return Message_Server_Template;
        }

        return null;
    }

}
