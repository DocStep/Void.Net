namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
public class Packet_Login_Refuse {
    public Packet_Login_Refuse (string message) {
        this.message = message;
    }

    public string message;

}
