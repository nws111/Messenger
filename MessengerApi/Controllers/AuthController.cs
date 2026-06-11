using Microsoft.AspNetCore.Mvc;
using MessengerApi.Data;
using MessengerApi.Models;

namespace MessengerApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;

    public AuthController(AppDbContext db)
    {
        _db = db;
    }

    [HttpPost("register")]
    public IActionResult Register([FromBody] AuthRequest request)
    {
        if (_db.Users.Any(u => u.Username == request.Username))
            return BadRequest("Пользователь с таким именем уже существует");

        var user = new User
        {
            Username = request.Username,
            Email = request.Email ?? string.Empty,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password)
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        return Ok(new { user.Id, user.Username });
    }

    [HttpPost("login")]
    public IActionResult Login([FromBody] AuthRequest request, [FromServices] IHttpContextAccessor accessor)
    {
        var user = _db.Users.FirstOrDefault(u => u.Username == request.Username);
        if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return Unauthorized("Неверное имя пользователя или пароль");

        accessor.HttpContext!.Session.SetInt32("UserId", user.Id);
        accessor.HttpContext!.Session.SetString("Username", user.Username);
        
        return Ok(new { user.Id, user.Username });
    }

    [HttpPost("logout")]
    public IActionResult Logout([FromServices] IHttpContextAccessor accessor)
    {
        accessor.HttpContext!.Session.Clear();
        return Ok("Выход выполнен");
    }

    [HttpGet("me")]
    public IActionResult Me([FromServices] IHttpContextAccessor accessor)
    {
        var userId = accessor.HttpContext!.Session.GetInt32("UserId");
        if (userId == null)
            return Unauthorized("Вы не вошли в систему");

        var user = _db.Users.Find(userId);
        return Ok(new { user!.Id, user.Username });
    }

    [HttpGet("users/search")]
    public IActionResult SearchUsers([FromQuery] string query)
    {
        var userId = HttpContext.Session.GetInt32("UserId");
        if (userId == null) return Unauthorized();

        var users = _db.Users
            .Where(u => u.Username.Contains(query) && u.Id != userId)
            .Select(u => new { u.Id, u.Username })
            .Take(10)
            .ToList();

        return Ok(users);
    }
}

public class AuthRequest
{
    public string Username { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string Password { get; set; } = string.Empty;
}