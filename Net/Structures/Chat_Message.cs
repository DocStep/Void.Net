namespace VoidNet;


public abstract class Chat_Message {

    public Guid guid;
    public Guid chatGuid;
    public long timestamp;

    public virtual string Message => string.Empty;
    public virtual string SourceName => string.Empty;
    public virtual string SourceNameFormated => string.Empty;


    protected string ToNameMessage () {
        return string.Concat(SourceNameFormated, ' ', Message);
    }

    public string ToDateNameMessage () {
        DateTime dateTime = NetConfig.long_time(timestamp);
        string dateTimeFormatted = dateTime.ToString(NetConfig.timeFormat);
        return string.Concat(dateTimeFormatted, ToNameMessage());
    }


    public override string ToString () {
        return ToDateNameMessage();
    }

}
