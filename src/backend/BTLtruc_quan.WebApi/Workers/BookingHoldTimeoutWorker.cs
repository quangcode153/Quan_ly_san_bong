using BTLtruc_quan.WebApi.Services.Bookings;

namespace BTLtruc_quan.WebApi.Workers;

public class BookingHoldTimeoutWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BookingHoldTimeoutWorker> _logger;

    public BookingHoldTimeoutWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<BookingHoldTimeoutWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var holdService = scope.ServiceProvider.GetRequiredService<IBookingHoldService>();
                var released = await holdService.ReleaseExpiredHeldBookingsAsync(stoppingToken);
                if (released > 0)
                {
                    _logger.LogInformation("Đã tự động giải phóng {Count} đơn giữ chỗ quá hạn 15 phút.", released);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Lỗi khi chạy BookingHoldTimeoutWorker.");
            }
        }
    }
}
