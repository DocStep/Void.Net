namespace VoidNet;

internal class Packet_Login_Request {
    public Packet_Login_Request (string login, string password) {
        this.login = login;
        this.password = password;
    }

    public string login;
    public string password;

}
