namespace Common;

public enum MessageType
{
    Hello = 1,
    Welcome,
    Chat,
    Private,
    Receipt,
    KeyRequest,
    Key,
    List,
    Nick,
    NickChanged,
    Join,
    Leave,
    Rooms,
    Context,
    FileStart,
    FileChunk,
    FileEnd,
    FileResult,
    System,
    Error,
}