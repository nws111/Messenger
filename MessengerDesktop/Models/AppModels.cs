namespace MessengerDesktop.Models;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
}

public class Chat
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsGroup { get; set; }
}

public class Message
{
    public int Id { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? AttachmentUrl { get; set; }
    public DateTime SentAt { get; set; }
    public User Sender { get; set; } = new();
}