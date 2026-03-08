namespace VoidNet.Server;


internal enum LoginCodes {
    Accepted = 0,
    WrongPassword = 1,
    NotRegistered = 2,

    AlreadyConnected = 3,

    InvalidPassword = 5,

    Version_Warning = 10,
    Version_Incompatible = 11,
}
