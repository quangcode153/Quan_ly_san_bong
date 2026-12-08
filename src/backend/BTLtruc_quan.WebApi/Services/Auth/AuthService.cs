using BTLtruc_quan.Shared.DTOs;
using BTLtruc_quan.Shared.Enums;
using BTLtruc_quan.WebApi.Data;
using BTLtruc_quan.WebApi.Entities.Users;
using BTLtruc_quan.WebApi.Services.Security;
using Microsoft.EntityFrameworkCore;

namespace BTLtruc_quan.WebApi.Services.Auth;

public class AuthService : IAuthService
{
    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;

    public AuthService(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        ITokenService tokenService)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
    }

    public async Task<ApiResponse<LoginResponseDto>> LoginAsync(LoginRequestDto request)
    {
        var identifier = request.UsernameOrEmailOrPhone?.Trim();
        if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(request.Password))
        {
            return ApiResponse<LoginResponseDto>.Fail("Vui lòng nhập tài khoản và mật khẩu.", 401);
        }

        var user = await _dbContext.Users
            .Include(u => u.Role)
            .Include(u => u.Branch)
            .FirstOrDefaultAsync(u =>
                (u.Email != null && u.Email == identifier) ||
                (u.Phone != null && u.Phone == identifier));

        if (user == null)
        {
            return ApiResponse<LoginResponseDto>.Fail("Sai tài khoản hoặc mật khẩu.", 401);
        }

        if (user.Status != UserStatus.Active)
        {
            var reason = string.IsNullOrWhiteSpace(user.LockReason)
                ? "Tài khoản đã bị khóa hoặc ngừng hoạt động."
                : $"Tài khoản đã bị khóa: {user.LockReason}";
            return ApiResponse<LoginResponseDto>.Fail(reason, 403);
        }

        if (string.IsNullOrWhiteSpace(user.PasswordHash) ||
            !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            return ApiResponse<LoginResponseDto>.Fail("Sai tài khoản hoặc mật khẩu.", 401);
        }

        user.LastLoginAt = DateTime.UtcNow;
        var response = await IssueTokensAsync(user);
        return ApiResponse<LoginResponseDto>.Ok(response, "Đăng nhập thành công.");
    }

    public async Task<ApiResponse<LoginResponseDto>> RegisterCustomerAsync(RegisterCustomerDto request)
    {
        var phone = request.Phone?.Trim();
        if (string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(request.Password))
        {
            return ApiResponse<LoginResponseDto>.Fail("Số điện thoại và mật khẩu không được để trống.", 400);
        }

        var phoneExists = await _dbContext.Users.AnyAsync(u => u.Phone == phone);
        if (phoneExists)
        {
            return ApiResponse<LoginResponseDto>.Fail("Số điện thoại đã được đăng ký.", 400);
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim();
            var emailExists = await _dbContext.Users.AnyAsync(u => u.Email == email);
            if (emailExists)
            {
                return ApiResponse<LoginResponseDto>.Fail("Email đã được đăng ký.", 400);
            }
        }

        var customerRole = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Code == "CUSTOMER");
        var roleId = customerRole?.Id ?? 4L;

        var newUser = new User
        {
            FullName = request.FullName.Trim(),
            Phone = phone,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            RoleId = roleId,
            Role = customerRole!,
            Status = UserStatus.Active,
            LastLoginAt = DateTime.UtcNow
        };

        _dbContext.Users.Add(newUser);
        await _dbContext.SaveChangesAsync();

        if (newUser.Role == null)
        {
            newUser.Role = customerRole ?? new Role { Id = roleId, Code = "CUSTOMER", Name = "Khách hàng" };
        }

        var response = await IssueTokensAsync(newUser);
        return ApiResponse<LoginResponseDto>.Ok(response, "Đăng ký tài khoản thành công.");
    }

    public async Task<ApiResponse<LoginResponseDto>> RefreshTokenAsync(RefreshTokenRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return ApiResponse<LoginResponseDto>.Fail("Refresh token không hợp lệ.", 401);
        }

        var storedToken = await _dbContext.AuthTokens
            .Include(t => t.User)
                .ThenInclude(u => u.Role)
            .Include(t => t.User)
                .ThenInclude(u => u.Branch)
            .FirstOrDefaultAsync(t =>
                t.TokenHash == request.RefreshToken &&
                t.Type == AuthTokenType.Refresh &&
                t.RevokedAt == null &&
                t.ExpiresAt > DateTime.UtcNow);

        if (storedToken == null || storedToken.User == null)
        {
            return ApiResponse<LoginResponseDto>.Fail("Refresh token đã hết hạn hoặc không hợp lệ.", 401);
        }

        if (storedToken.User.Status != UserStatus.Active)
        {
            return ApiResponse<LoginResponseDto>.Fail("Tài khoản đã bị khóa hoặc ngừng hoạt động.", 403);
        }

        storedToken.RevokedAt = DateTime.UtcNow;
        storedToken.UsedAt = DateTime.UtcNow;

        var response = await IssueTokensAsync(storedToken.User);
        return ApiResponse<LoginResponseDto>.Ok(response, "Làm mới phiên đăng nhập thành công.");
    }

    public async Task<ApiResponse<bool>> LogoutAsync(long userId, string? refreshToken = null)
    {
        var activeTokens = await _dbContext.AuthTokens
            .Where(t => t.UserId == userId && t.Type == AuthTokenType.Refresh && t.RevokedAt == null)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            activeTokens = activeTokens.Where(t => t.TokenHash == refreshToken).ToList();
        }

        foreach (var token in activeTokens)
        {
            token.RevokedAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true, "Đăng xuất thành công.");
    }

    public async Task<ApiResponse<UserDto>> GetProfileAsync(long userId)
    {
        var user = await _dbContext.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            return ApiResponse<UserDto>.Fail("Không tìm thấy người dùng.", 404);
        }

        return ApiResponse<UserDto>.Ok(new UserDto
        {
            Id = (int)user.Id,
            Username = user.Email ?? user.Phone ?? user.Id.ToString(),
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.Phone,
            Role = MapUserRole(user.Role?.Code),
            IsActive = user.Status == UserStatus.Active,
            CreatedAt = user.CreatedAt
        });
    }

    private async Task<LoginResponseDto> IssueTokensAsync(User user)
    {
        var accessToken = _tokenService.GenerateAccessToken(user);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var expiresAt = DateTime.UtcNow.AddMinutes(60);

        _dbContext.AuthTokens.Add(new AuthToken
        {
            UserId = user.Id,
            Type = AuthTokenType.Refresh,
            TokenHash = refreshToken,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        });
        await _dbContext.SaveChangesAsync();

        var role = MapUserRole(user.Role?.Code);
        return new LoginResponseDto
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            UserId = (int)user.Id,
            Username = user.Email ?? user.Phone ?? user.FullName,
            FullName = user.FullName,
            Role = role,
            ExpiresAt = expiresAt,
            User = new UserInfoDto
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Phone = user.Phone,
                Role = role,
                BranchId = user.BranchId,
                BranchName = user.Branch?.Name
            }
        };
    }

    private static UserRole MapUserRole(string? roleCode) => roleCode?.ToUpperInvariant() switch
    {
        "ADMIN" => UserRole.Admin,
        "BRANCH_MANAGER" => UserRole.BranchManager,
        "STAFF" => UserRole.Staff,
        _ => UserRole.Customer
    };
}
