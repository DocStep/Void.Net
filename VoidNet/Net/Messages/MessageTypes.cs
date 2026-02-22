internal enum MessageTypes : byte {
    Login_Request = 1,
    Login_Refuse = 2,
    Login_Accept = 3,
    Sync_Server_LoginsAll = 4,
    Sync_Server_ChatAll = 5,
    //Sync_Server_Finished = 6,

    LogOut = 8,

    ChangePassword_Reqiest = 10,
    ChangePassword_Accept = 11,
    ChangePassword_Refuse = 12,

    ServerMessage = 20,

    Sync_Client_LoginsAll = 30,
    Sync_Client_Login = 31,
    Sync_Client_ChatAll = 32,
    Sync_Client_Finished = 33,

    ChatServer = 100,
    ChatClient = 101,

    FileClient = 110,
    FileServer = 111,
}
