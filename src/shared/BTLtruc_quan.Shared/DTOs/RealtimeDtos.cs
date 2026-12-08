using BTLtruc_quan.Shared.Enums;

namespace BTLtruc_quan.Shared.Enums
{
    public enum TimeSlotState
    {
        Available = 0,
        Holding = 1,
        Booked = 2,
        InUse = 3,
        Maintenance = 4
    }
}

namespace BTLtruc_quan.Shared.DTOs
{
    public class SlotStateChangedMessage
    {
        public long BranchId { get; set; }
        public long CourtId { get; set; }
        public long TimeSlotId { get; set; }
        public DateOnly SlotDate { get; set; }
        public TimeSlotState NewState { get; set; }
        public long? BookingId { get; set; }
        public string? BookingCode { get; set; }
    }
}
