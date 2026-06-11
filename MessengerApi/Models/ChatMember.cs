namespace MessengerApi.Models;

public class ChatMember
{
    public int Id { get; set; }
    public int ChatId { get; set; }
    public int UserId { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public Chat Chat { get; set; } = null!;
    public User User { get; set; } = null!;
}