using System.Text;
using BTLtruc_quan.WebApi.Data;
using BTLtruc_quan.WebApi.Hubs;
using BTLtruc_quan.WebApi.Services;
using BTLtruc_quan.WebApi.Services.Auth;
using BTLtruc_quan.WebApi.Services.Bookings;
using BTLtruc_quan.WebApi.Services.Courts;
using BTLtruc_quan.WebApi.Services.Security;
using BTLtruc_quan.WebApi.Workers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// 1. Cấu hình CSDL SQL Server với EF Core & Snake Case
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=localhost;Database=BTLtruc_quanDb;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlServer(connectionString)
           .UseSnakeCaseNamingConvention();
});

// 2. Đăng ký Services, SignalR, Background Workers & Controllers
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IBookingHoldService, BookingHoldService>();
builder.Services.AddScoped<IBookingNoShowService, BookingNoShowService>();
builder.Services.AddScoped<ICourtService, CourtService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IPosService, PosService>();
builder.Services.AddScoped<IBranchManagementService, BranchManagementService>();

builder.Services.AddHostedService<BookingHoldTimeoutWorker>();
builder.Services.AddHostedService<BookingNoShowWorker>();

builder.Services.AddSignalR();

// Cấu hình JWT Authentication & RBAC
var jwtSecret = builder.Configuration["JwtSettings:SecretKey"]
    ?? "BTLtrucQuan_Default_SuperSecret_Key_2026_ChangeInProd!@#";
var jwtIssuer = builder.Configuration["JwtSettings:Issuer"] ?? "SportChainAuthServer";
var jwtAudience = builder.Configuration["JwtSettings:Audience"] ?? "SportChainApp";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/court"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 3. Cấu hình CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// 4. Tự động kiểm tra và áp dụng Migrations + Seed Data khi khởi động
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var dbContext = services.GetRequiredService<AppDbContext>();
        if (dbContext.Database.IsRelational())
        {
            dbContext.Database.Migrate();
            DbInitializer.SeedAsync(dbContext).GetAwaiter().GetResult();
            logger.LogInformation("Đã đồng bộ CSDL SQL Server và nạp Seed Data thành công.");
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Chưa thể kết nối CSDL SQL Server để tự động chạy migration. Vui lòng kiểm tra dịch vụ SQL Server và chuỗi kết nối trong appsettings.json.");
    }
}

// 5. Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<CourtHub>("/hubs/court");

app.Run();
