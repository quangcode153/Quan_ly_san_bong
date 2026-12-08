using BTLtruc_quan.Shared.DTOs;

namespace BTLtruc_quan.WebApi.Services.Auth;

public interface IAuthService
{
    Task<ApiResponse<LoginResponseDto>> LoginAsync(LoginRequestDto request);
    Task<ApiResponse<LoginResponseDto>> RegisterCustomerAsync(RegisterCustomerDto request);
    Task<ApiResponse<LoginResponseDto>> RefreshTokenAsync(RefreshTokenRequestDto request);
    Task<ApiResponse<bool>> LogoutAsync(long userId, string? refreshToken = null);
    Task<ApiResponse<UserDto>> GetProfileAsync(long userId);
}
