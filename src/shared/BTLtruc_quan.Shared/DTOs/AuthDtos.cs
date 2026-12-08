using BTLtruc_quan.Shared.Enums;

namespace BTLtruc_quan.Shared.DTOs;

public class LoginRequestDto
{
    private string _username = string.Empty;

    public string Username
    {
        get => _username;
        set => _username = value;
    }

    public string UsernameOrEmailOrPhone
    {
        get => _username;
        set => _username = value;
    }

    public string Password { get; set; } = string.Empty;
}

public class RegisterCustomerDto
{
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string Password { get; set; } = string.Empty;
}

public class RefreshTokenRequestDto
{
    public string RefreshToken { get; set; } = string.Empty;
}

public class UserInfoDto
{
    public long Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public UserRole Role { get; set; }
    public long? BranchId { get; set; }
    public string? BranchName { get; set; }
}

public class LoginResponseDto
{
    private string _token = string.Empty;

    public string Token
    {
        get => _token;
        set => _token = value;
    }

    public string AccessToken
    {
        get => _token;
        set => _token = value;
    }

    public string RefreshToken { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string RoleName => Role.ToString();
    public DateTime ExpiresAt { get; set; }
    public UserInfoDto User { get; set; } = new();
}

public class UserDto
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}
