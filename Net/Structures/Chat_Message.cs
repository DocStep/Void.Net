namespace VoidNet;


public abstract class Chat_Message {

    public Guid guid;
    public Guid roomGuid;
    public long timestamp;

    [Newtonsoft.Json.JsonIgnore] 
    public virtual string Message => string.Empty;
    [Newtonsoft.Json.JsonIgnore] 
    public virtual string SourceName => string.Empty;
    [Newtonsoft.Json.JsonIgnore] 
    public virtual string SourceNameFormated => string.Empty;


    protected string ToNameMessage () {
        return string.Concat(SourceNameFormated, Message);
    }

    public string ToDateFormated () {
        DateTime dateTime = NetConfig.long_time(timestamp);
        string dateTimeFormatted = dateTime.ToString(NetConfig.timeFormat);
        return dateTimeFormatted;
    }
    public string ToDateNameMessage () {
        return string.Concat(ToDateFormated(), ToNameMessage());
    }


    public override string ToString () {
        return ToDateNameMessage();
    }

}
