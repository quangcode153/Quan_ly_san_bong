using BTLtruc_quan.WebApi.Services.Bookings;

namespace BTLtruc_quan.WebApi.Workers;

public class BookingNoShowWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BookingNoShowWorker> _logger;

    public BookingNoShowWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<BookingNoShowWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var noShowService = scope.ServiceProvider.GetRequiredService<IBookingNoShowService>();
                var processed = await noShowService.ProcessNoShowBookingsAsync(stoppingToken);
                if (processed > 0)
                {
                    _logger.LogInformation("Đã xử lý {Count} đơn No-Show.", processed);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Lỗi khi chạy BookingNoShowWorker.");
            }
        }
    }
}
