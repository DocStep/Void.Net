namespace VoidNet;


public class Chat_Message_TimeStamp : Chat_Message {
    public Chat_Message_TimeStamp () {
        guid = NetConfig.guid;
        timestamp = NetConfig.currectTimeLong;
    }

    public override string ToString () {
        return ToDateFormated();
    }

}
