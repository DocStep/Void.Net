internal enum MessageTypes : byte {
    LogIn_Reqiest = 1,
    LogIn_Accept = 2,
    LogIn_Refuse = 3,

    LogOut = 5,

    ChangePassword_Reqiest = 10,
    ChangePassword_Accept = 11,
    ChangePassword_Refuse = 12,

    ScrollToEnd = 50,

    Chat = 100,
}
