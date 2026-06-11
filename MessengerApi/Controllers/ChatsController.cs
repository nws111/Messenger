using Microsoft.AspNetCore.Mvc;
using MessengerApi.Data;
using MessengerApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using MessengerApi.Hubs;

namespace MessengerApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ChatsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _accessor;
    private readonly IHubContext<ChatHub> _hub;

    public ChatsController(AppDbContext db, IHttpContextAccessor accessor, IHubContext<ChatHub> hub)
    {
        _db = db;
        _accessor = accessor;
        _hub = hub;
    }

    private int? GetCurrentUserId()
    {
        var userId = _accessor.HttpContext!.Session.GetInt32("UserId");
        
        return userId;
    }

    [HttpPost]
    public IActionResult CreateChat([FromBody] CreateChatRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized("Сначала войдите в систему");

        var chat = new Chat
        {
            Name = request.Name,
            IsGroup = request.MemberIds.Count > 1
        };

        _db.Chats.Add(chat);
        _db.SaveChanges();

        var members = new List<int>(request.MemberIds) { userId.Value };
        foreach (var memberId in members.Distinct())
        {
            _db.ChatMembers.Add(new ChatMember
            {
                ChatId = chat.Id,
                UserId = memberId
            });
        }

        _db.SaveChanges();
        return Ok(new { chat.Id, chat.Name, chat.IsGroup });
    }

    [HttpGet]
    public IActionResult GetMyChats()
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized("Сначала войдите в систему");

        var chats = _db.ChatMembers
            .Where(cm => cm.UserId == userId)
            .Include(cm => cm.Chat)
            .Select(cm => new
            {
                cm.Chat.Id,
                cm.Chat.Name,
                cm.Chat.IsGroup,
                cm.Chat.CreatedAt
            })
            .ToList();

        return Ok(chats);
    }

    [HttpGet("{id}")]
    public IActionResult GetChat(int id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized("Сначала войдите в систему");

        var isMember = _db.ChatMembers.Any(cm => cm.ChatId == id && cm.UserId == userId);
        if (!isMember) return Unauthorized("Нет доступа к этому чату");

        var chat = _db.Chats
            .Include(c => c.Members)
            .ThenInclude(m => m.User)
            .FirstOrDefault(c => c.Id == id);

        if (chat == null) return NotFound();

        return Ok(new
        {
            chat.Id,
            chat.Name,
            chat.IsGroup,
            Members = chat.Members.Select(m => new { m.User.Id, m.User.Username })
        });
    }

    [HttpPost("{id}/messages")]
    public async Task<IActionResult> SendMessage(int id, [FromBody] SendMessageRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized("Сначала войдите в систему");

        var isMember = _db.ChatMembers.Any(cm => cm.ChatId == id && cm.UserId == userId);
        if (!isMember) return Unauthorized("Нет доступа к этому чату");

        var message = new Message
        {
            ChatId = id,
            SenderId = userId.Value,
            Content = request.Content,
            AttachmentUrl = request.AttachmentUrl
        };

        _db.Messages.Add(message);
        _db.SaveChanges();

        await _hub.Clients.Group(id.ToString()).SendAsync("ReceiveMessage", new
        {
            message.Id,
            message.Content,
            message.SentAt,
            message.AttachmentUrl,
            ChatId = id,
            Sender = new { Id = userId, Username = _db.Users.Find(userId)!.Username }
        });

        return Ok(new { message.Id, message.Content, message.SentAt });
    }

    [HttpGet("{id}/messages")]
    public IActionResult GetMessages(int id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized("Сначала войдите в систему");

        var isMember = _db.ChatMembers.Any(cm => cm.ChatId == id && cm.UserId == userId);
        if (!isMember) return Unauthorized("Нет доступа к этому чату");

        var messages = _db.Messages
            .Where(m => m.ChatId == id)
            .Include(m => m.Sender)
            .OrderBy(m => m.SentAt)
            .Select(m => new
            {
                m.Id,
                m.Content,
                m.SentAt,
                m.AttachmentUrl,
                Sender = new { m.Sender.Id, m.Sender.Username }
            })
            .ToList();

        return Ok(messages);
    }

    [HttpGet("direct/{otherUserId}")]
    public IActionResult GetOrCreateDirect(int otherUserId)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized("Сначала войдите в систему");

        var otherUser = _db.Users.Find(otherUserId);
        if (otherUser == null) return NotFound("Пользователь не найден");

        var existingChat = _db.ChatMembers
            .Where(cm => cm.UserId == userId)
            .Select(cm => cm.ChatId)
            .Intersect(
                _db.ChatMembers
                    .Where(cm => cm.UserId == otherUserId)
                    .Select(cm => cm.ChatId)
            )
            .FirstOrDefault(chatId =>
                !_db.Chats.First(c => c.Id == chatId).IsGroup
            );

        if (existingChat != 0)
            return Ok(new { id = existingChat, name = otherUser.Username, isGroup = false });

        var chat = new Chat
        {
            Name = otherUser.Username,
            IsGroup = false
        };
        _db.Chats.Add(chat);
        _db.SaveChanges();

        _db.ChatMembers.AddRange(
            new ChatMember { ChatId = chat.Id, UserId = userId.Value },
            new ChatMember { ChatId = chat.Id, UserId = otherUserId }
        );
        _db.SaveChanges();

        return Ok(new { chat.Id, name = otherUser.Username, chat.IsGroup });
    }
}

public class CreateChatRequest
{
    public string Name { get; set; } = string.Empty;
    public List<int> MemberIds { get; set; } = new();
}

public class SendMessageRequest
{
    public string Content { get; set; } = string.Empty;
    public string? AttachmentUrl { get; set; }
}