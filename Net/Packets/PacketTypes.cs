public enum PacketTypes : byte {
    None = 0,

    Login_Request = 1,
    //Sync_Client_Logins = 2,
    Sync_Data = 2,
    Login_Accept = 4,
    Login_Refuse = 6,

    LogOut_Server = 8,
    LogOut_Client = 8,

    ChangePassword_Client_Reqiest = 10,
    ChangePassword_Server_Accept = 11,
    ChangePassword_Server_Refuse = 12,

    Server_Message = 20,
    Server_Message_Status = 21,

    Sync_Server_Logins = 30,
    Sync_Server_Login = 31,
    Sync_Server_Rooms = 33,
    Sync_Server_Finished = 34,

    Sync_Server_User_Connected = 40,
    Sync_Server_User_Connected_All = 41,
    Sync_Server_User_Disconnected = 42,

    Room_Create = 50,
    Room_Delete = 51,
    Room_Update = 52,

    Chat_Server = 100,
    Chat_Client = 101,
    Chat_Edit = 102,
    Chat_Delete = 103,

    Chat_File = 110,
    File_Request = 111,

    /// Chunked file transfer (files can be up to NetConfig.maxFileSize).
    /// File_Upload_Start: Packet_File JSON; File_Upload_Chunk: [16-byte guid][bytes];
    /// File_Upload_End: [16-byte guid][1-byte status].
    /// File_Notify: Packet_File_Server JSON metadata; File_Download_Chunk: [16-byte guid][bytes];
    /// File_Download_End: [16-byte guid][1-byte status].
    File_Upload_Start = 112,
    File_Upload_Chunk = 113,
    File_Upload_End = 114,
    File_Notify = 115,
    File_Download_Chunk = 116,
    File_Download_End = 117,

    Profile_Update_Client = 60,
}
