namespace VoidNet;


[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal class Packet_Login_Refuse {
    internal Packet_Login_Refuse (string message) {
        this.message = message;
    }

    internal string message;

}
