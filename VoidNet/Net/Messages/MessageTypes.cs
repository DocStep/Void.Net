internal enum MessageTypes : byte {
    Login_Request = 1,
    Login_Accept = 2,
    Login_Refuse = 3,

    LogOut = 5,

    ChangePassword_Reqiest = 10,
    ChangePassword_Accept = 11,
    ChangePassword_Refuse = 12,

    ServerMessage = 20,

    ServerSync_LoginsAll = 30,
    ServerSync_Login = 31,

    //ScrollToEnd = 50,

    ChatServer = 100,
    ChatClient = 101,
    ServerSync_ChatServerAll = 102,
}
