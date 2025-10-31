using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// CORS
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));

// EF Core
builder.Services.AddDbContext<AppDb>(opt =>
    opt.UseSqlite(builder.Configuration.GetConnectionString("sqlite")));

// Auth
var jwtKey = builder.Configuration["Jwt:Key"] ?? "dev_secret_key_change_me";
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
builder.Services.AddAuthentication(o =>
{
    o.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    o.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = key,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "PLC API", Version = "v1" });
    var scheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Authorization header using the Bearer scheme."
    };
    c.AddSecurityDefinition("Bearer", scheme);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { scheme, new List<string>() }
    });
});

builder.Services.AddScoped<TokenService>();

var app = builder.Build();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

// Ensure DB
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    db.Database.EnsureCreated();
}

app.MapGet("/", () => Results.Redirect("/swagger"));

// Auth
app.MapPost("/api/v1/auth/register", async (AppDb db, RegisterDto dto) =>
{
    if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
        return Results.BadRequest("Email & password required");
    if (await db.Users.AnyAsync(u => u.Email == dto.Email.Trim().ToLower()))
        return Results.Conflict("Email already exists");

    var user = new User
    {
        Email = dto.Email.Trim().ToLower(),
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password)
    };
    db.Users.Add(user);
    await db.SaveChangesAsync();
    return Results.Created($"/api/v1/users/{user.Id}", new { user.Id, user.Email });
});

app.MapPost("/api/v1/auth/login", async (AppDb db, TokenService tokens, LoginDto dto) =>
{
    var email = dto.Email.Trim().ToLower();
    var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
    if (user is null || !BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
        return Results.Unauthorized();
    var jwt = tokens.Create(user);
    return Results.Ok(new { token = jwt });
});

// Projects
app.MapGet("/api/v1/projects", async (AppDb db, HttpContext ctx) =>
{
    var userId = ctx.User.Id();
    var items = await db.Projects.Where(p => p.OwnerId == userId)
        .OrderByDescending(p => p.CreatedAt).ToListAsync();
    return Results.Ok(items);
}).RequireAuthorization();

app.MapPost("/api/v1/projects", async (AppDb db, HttpContext ctx, CreateProjectDto dto) =>
{
    if (string.IsNullOrWhiteSpace(dto.Title) || dto.Title.Length < 3 || dto.Title.Length > 100)
        return Results.BadRequest("Title 3-100 chars");
    if (dto.Description?.Length > 500) return Results.BadRequest("Description <= 500 chars");

    var p = new Project
    {
        Title = dto.Title.Trim(),
        Description = dto.Description?.Trim(),
        CreatedAt = DateTime.UtcNow,
        OwnerId = ctx.User.Id()
    };
    db.Projects.Add(p);
    await db.SaveChangesAsync();
    return Results.Created($"/api/v1/projects/{p.Id}", p);
}).RequireAuthorization();

app.MapDelete("/api/v1/projects/{id}", async (AppDb db, HttpContext ctx, Guid id) =>
{
    var p = await db.Projects.Include(x => x.Tasks).FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == ctx.User.Id());
    if (p is null) return Results.NotFound();
    db.Tasks.RemoveRange(p.Tasks);
    db.Projects.Remove(p);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

// Tasks
app.MapGet("/api/v1/projects/{projectId}/tasks", async (AppDb db, HttpContext ctx, Guid projectId) =>
{
    var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == projectId && x.OwnerId == ctx.User.Id());
    if (p is null) return Results.NotFound();
    var items = await db.Tasks.Where(t => t.ProjectId == projectId).OrderBy(t => t.IsCompleted).ThenBy(t => t.DueDate).ToListAsync();
    return Results.Ok(items);
}).RequireAuthorization();

app.MapPost("/api/v1/projects/{projectId}/tasks", async (AppDb db, HttpContext ctx, Guid projectId, CreateTaskDto dto) =>
{
    var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == projectId && x.OwnerId == ctx.User.Id());
    if (p is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(dto.Title)) return Results.BadRequest("Title required");
    var t = new TaskItem
    {
        Title = dto.Title.Trim(),
        DueDate = dto.DueDate,
        IsCompleted = false,
        ProjectId = p.Id
    };
    db.Tasks.Add(t);
    await db.SaveChangesAsync();
    return Results.Created($"/api/v1/projects/{projectId}/tasks/{t.Id}", t);
}).RequireAuthorization();

app.MapPut("/api/v1/projects/{projectId}/tasks/{taskId}", async (AppDb db, HttpContext ctx, Guid projectId, Guid taskId, UpdateTaskDto dto) =>
{
    var t = await db.Tasks.Include(x => x.Project).FirstOrDefaultAsync(x => x.Id == taskId && x.ProjectId == projectId);
    if (t is null || t.Project?.OwnerId != ctx.User.Id()) return Results.NotFound();
    if (!string.IsNullOrWhiteSpace(dto.Title)) t.Title = dto.Title!.Trim();
    t.DueDate = dto.DueDate;
    if (dto.IsCompleted.HasValue) t.IsCompleted = dto.IsCompleted.Value;
    await db.SaveChangesAsync();
    return Results.Ok(t);
}).RequireAuthorization();

app.MapDelete("/api/v1/projects/{projectId}/tasks/{taskId}", async (AppDb db, HttpContext ctx, Guid projectId, Guid taskId) =>
{
    var t = await db.Tasks.Include(x => x.Project).FirstOrDefaultAsync(x => x.Id == taskId && x.ProjectId == projectId);
    if (t is null || t.Project?.OwnerId != ctx.User.Id()) return Results.NotFound();
    db.Tasks.Remove(t);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

app.MapPost("/api/v1/projects/{projectId}/tasks/{taskId}/toggle", async (AppDb db, HttpContext ctx, Guid projectId, Guid taskId) =>
{
    var t = await db.Tasks.Include(x => x.Project).FirstOrDefaultAsync(x => x.Id == taskId && x.ProjectId == projectId);
    if (t is null || t.Project?.OwnerId != ctx.User.Id()) return Results.NotFound();
    t.IsCompleted = !t.IsCompleted;
    await db.SaveChangesAsync();
    return Results.Ok(t);
}).RequireAuthorization();

// Smart Scheduler
app.MapPost("/api/v1/projects/{projectId}/schedule", async (AppDb db, HttpContext ctx, Guid projectId, ScheduleInput input) =>
{
    var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == projectId && x.OwnerId == ctx.User.Id());
    if (p is null) return Results.NotFound();
    var tasks = await db.Tasks.Where(t => t.ProjectId == projectId && !t.IsCompleted).ToListAsync();
    // Simple greedy schedule: sort by due date (nulls last), assign daily capacity
    var start = input.StartDate?.Date ?? DateTime.UtcNow.Date;
    var capacity = Math.Max(1, input.TasksPerDay);
    var ordered = tasks.OrderBy(t => t.DueDate ?? DateTime.MaxValue).ToList();
    var plan = new List<DayPlan>();
    var day = start;
    int idx = 0;
    while (idx < ordered.Count)
    {
        var todays = ordered.Skip(idx).Take(capacity).Select(t => new PlannedTask { TaskId = t.Id, Title = t.Title }).ToList();
        plan.Add(new DayPlan { Date = day, Tasks = todays });
        idx += todays.Count;
        day = day.AddDays(1);
    }
    return Results.Ok(new ScheduleOutput { ProjectId = projectId, Plan = plan });
}).RequireAuthorization();

app.Run();

// Models + DTOs + DB + helpers

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public List<Project> Projects { get; set; } = new();
}

public class Project
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid OwnerId { get; set; }
    public User? Owner { get; set; }
    public List<TaskItem> Tasks { get; set; } = new();
}

public class TaskItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public bool IsCompleted { get; set; }
    public Guid ProjectId { get; set; }
    public Project? Project { get; set; }
}

// DTOs
public record RegisterDto(string Email, string Password);
public record LoginDto(string Email, string Password);
public record CreateProjectDto(string Title, string? Description);
public record CreateTaskDto(string Title, DateTime? DueDate);
public record UpdateTaskDto(string? Title, DateTime? DueDate, bool? IsCompleted);
public record ScheduleInput(int TasksPerDay = 3, DateTime? StartDate = null);
public record ScheduleOutput
{
    public Guid ProjectId { get; init; }
    public List<DayPlan> Plan { get; init; } = new();
}
public record DayPlan
{
    public DateTime Date { get; init; }
    public List<PlannedTask> Tasks { get; init; } = new();
}
public record PlannedTask
{
    public Guid TaskId { get; init; }
    public string Title { get; init; } = string.Empty;
}

// DbContext
public class AppDb : DbContext
{
    public AppDb(DbContextOptions<AppDb> options) : base(options) { }
    public DbSet<User> Users => Set<User>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
}

// Token service + identity helpers
public class TokenService
{
    private readonly IConfiguration _cfg;
    public TokenService(IConfiguration cfg) { _cfg = cfg; }
    public string Create(User u)
    {
        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(_cfg["Jwt:Key"] ?? "dev_secret_key_change_me"));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[] { new System.Security.Claims.Claim("sub", u.Id.ToString()), new System.Security.Claims.Claim("email", u.Email) };
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: creds);
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }
}

public static class IdentityExtensions
{
    public static Guid Id(this System.Security.Claims.ClaimsPrincipal user)
    {
        var id = user.FindFirst("sub")?.Value;
        return id is null ? Guid.Empty : Guid.Parse(id);
    }
}