internal enum MessageTypes : byte {
    Login_Request = 1,
    Login_Refuse = 2,
    Login_Accept = 3,
    Sync_Server_LoginsAll = 4,
    Sync_Server_ChatAll = 5,
    //Sync_Server_Finished = 6,

    LogOut = 8,

    ChangePassword_Client_Reqiest = 10,
    ChangePassword_Server_Accept = 11,
    ChangePassword_Server_Refuse = 12,

    Server_Message = 20,
    Server_Message_Status = 21,

    Sync_Client_LoginsAll = 30,
    Sync_Client_Login = 31,
    Sync_Client_ChatAll = 32,
    Sync_Client_Finished = 33,

    Chat_Server = 100,
    Chat_Client = 101,

    File_Client = 110,
    File_Server = 111,
}
