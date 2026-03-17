namespace VoidNet;


public class Chat_Message_TimeStamp : Chat_Message {
    public Chat_Message_TimeStamp (long timestamp) {
        guid = NetConfig.guid;
        dateTime = NetConfig.long_time(timestamp);
    }

    [Newtonsoft.Json.JsonIgnore] 
    DateTime dateTime;


    public override string ToString () {
        return dateTime.ToString(NetConfig.dateFormat);
    }

}
