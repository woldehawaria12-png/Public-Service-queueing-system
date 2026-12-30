namespace BusQueue.Client.Models;

public class AuthUser
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Organization { get; set; } = "";
    public string? Gender { get; set; }
    public string? PhoneNumber { get; set; }
    public string Role { get; set; } = "";
    public string? PhotoUrl { get; set; }
    public string? InstitutionPhotoUrl { get; set; }
    public string? AssignedBusId { get; set; }
}

public class AuthResponse
{
    public AuthUser User { get; set; } = new();
    public string Token { get; set; } = "";
}

public class ProfileResponse
{
    public AuthUser User { get; set; } = new();
}

public class Bus
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string SideNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string BusType { get; set; } = "";
    public string? Direction { get; set; }
    public string Route { get; set; } = "";
    public string? StartLocation { get; set; }
    public string? Destination { get; set; }
    public int Capacity { get; set; }
    public string? DriverFullName { get; set; }
    public string? DriverPhone { get; set; }
    public bool Active { get; set; }
    public string? Model { get; set; }
    public string? Manufacturer { get; set; }
    public int? ManufacturingYear { get; set; }
    public string? FuelType { get; set; }
    public string? InsuranceExpiryDate { get; set; }
    public string? InspectionDate { get; set; }
    public int? CurrentMileage { get; set; }
    public string? OperationalStatus { get; set; }
}

public static class OrgDisplay
{
    public const string DefaultOrg = "ፐብሊክ ሰርቪስ ትራንስፖርት አገልግሎት";
    public const string ShortOrg = "ድርጅት / ቢሮ";

    public static string Label(string? org) =>
        string.IsNullOrWhiteSpace(org) || org.Trim() == DefaultOrg ? ShortOrg : org;
}

public class OrgHeadDriver
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string DriverNumber { get; set; } = "";
}

public class TransportDriver
{
    public string Id { get; set; } = "";
    public string DriverNumber { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Gender { get; set; }
    public string Phone { get; set; } = "";
    public string? Address { get; set; }
    public string? LicenseNumber { get; set; }
    public string? LicenseCategory { get; set; }
    public string? LicenseExpiryDate { get; set; }
    public string? EmploymentDate { get; set; }
    public string? PhotoUrl { get; set; }
    public string Status { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
}

public class TransportAccident
{
    public string Id { get; set; } = "";
    public string AccidentNumber { get; set; } = "";
    public string BusId { get; set; } = "";
    public string? DriverId { get; set; }
    public string AccidentDate { get; set; } = "";
    public string? AccidentTime { get; set; }
    public string Location { get; set; } = "";
    public string? Description { get; set; }
    public string? AccidentType { get; set; }
    public string? InjuryInfo { get; set; }
    public string? PropertyDamage { get; set; }
    public decimal? EstimatedCost { get; set; }
    public string? PoliceReport { get; set; }
    public string? EvidenceUrl { get; set; }
    public string Status { get; set; } = "";
    public string? InvestigationResult { get; set; }
    public string? Resolution { get; set; }
    public string? InvestigatorId { get; set; }
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
    public AccidentBusRef? Bus { get; set; }
    public AccidentDriverRef? Driver { get; set; }
}

public class AccidentBusRef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string SideNumber { get; set; } = "";
}

public class AccidentDriverRef
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string DriverNumber { get; set; } = "";
}

public class TransportDeployment
{
    public string Id { get; set; } = "";
    public string DeploymentDate { get; set; } = "";
    public string DriverId { get; set; } = "";
    public string BusId { get; set; } = "";
    public string? Destination { get; set; }
    public string? ServiceLocation { get; set; }
    public string? DepartureTime { get; set; }
    public string? ReturnTime { get; set; }
    public string? DutyType { get; set; }
    public string Status { get; set; } = "";
    public string? Remarks { get; set; }
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
    public DeploymentDriverRef? Driver { get; set; }
    public DeploymentBusRef? Bus { get; set; }
}

public class DeploymentDriverRef
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string DriverNumber { get; set; } = "";
    public string? Phone { get; set; }
}

public class DeploymentBusRef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string SideNumber { get; set; } = "";
    public string? Route { get; set; }
}

public class TransportDashboard
{
    public int TotalDrivers { get; set; }
    public int DriversOnDuty { get; set; }
    public int TotalBuses { get; set; }
    public int AvailableBuses { get; set; }
    public int ActiveDeployments { get; set; }
    public int TodayDeployments { get; set; }
    public int ReportedAccidents { get; set; }
    public int PendingInvestigations { get; set; }
    public int ExpiredLicenses { get; set; }
    public int ExpiringLicensesSoon { get; set; }
    public int BusesUnderMaintenance { get; set; }
    public List<BusStatusCount> BusStatusCounts { get; set; } = new();
    public List<DashboardDeployment> UpcomingDeployments { get; set; } = new();
    public List<DashboardAccident> RecentAccidents { get; set; } = new();
}

public class BusStatusCount
{
    public string Status { get; set; } = "";
    public int Count { get; set; }
}

public class DashboardDeployment
{
    public string Id { get; set; } = "";
    public string DeploymentDate { get; set; } = "";
    public string? DepartureTime { get; set; }
    public string? Destination { get; set; }
    public string Status { get; set; } = "";
    public DashboardDriverRef? Driver { get; set; }
    public DashboardBusRef? Bus { get; set; }
}

public class DashboardDriverRef
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string DriverNumber { get; set; } = "";
}

public class DashboardBusRef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public string SideNumber { get; set; } = "";
}

public class DashboardAccident
{
    public string Id { get; set; } = "";
    public string AccidentNumber { get; set; } = "";
    public string AccidentDate { get; set; } = "";
    public string Location { get; set; } = "";
    public string Status { get; set; } = "";
    public string? AccidentType { get; set; }
    public DashboardBusRef? Bus { get; set; }
    public DashboardDriverRef? Driver { get; set; }
}

public class SiteAdmin
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Organization { get; set; } = "";
    public string Status { get; set; } = "";
    public string? AssignedBusId { get; set; }
    public string? BusName { get; set; }
    public string? BusSideNumber { get; set; }
    public string CreatedAt { get; set; } = "";
}

public class BoardingCounts
{
    public int Boarded { get; set; }
    public int NotBoarded { get; set; }
    public int Cancelled { get; set; }
    public int Total { get; set; }
}

public class RegistrationWindow
{
    public bool Open { get; set; }
    public string? NextOpenUtc { get; set; }
    public string? NextOpenLocal { get; set; }
    public string Timezone { get; set; } = "";
    public string EffectiveFromUtc { get; set; } = "";
    public List<RegistrationWindowSlot> Windows { get; set; } = new();
}

public class RegistrationWindowSlot
{
    public string Label { get; set; } = "";
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
}

public class SiteAdminPassenger
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Organization { get; set; } = "";
    public string Status { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string? BusId { get; set; }
    public string? BusName { get; set; }
    public string? BusSideNumber { get; set; }
    public string ReassignTo { get; set; } = "";
}

public class PassengerStatsBucket
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public int Count { get; set; }
}

public class PassengerStatsDirection
{
    public string Direction { get; set; } = "";
    public int Count { get; set; }
}

public class PassengerStats
{
    public string Period { get; set; } = "";
    public int Total { get; set; }
    public List<PassengerStatsBucket> Buckets { get; set; } = new();
    public List<PassengerStatsDirection> ByDirection { get; set; } = new();
}

public class QueuePassenger
{
    public string FullName { get; set; } = "";
    public string Organization { get; set; } = "";
    public string? Phone { get; set; }
    public string? PhotoUrl { get; set; }
    public string? InstitutionPhotoUrl { get; set; }
}

public class QueueBus
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string SideNumber { get; set; } = "";
    public string Route { get; set; } = "";
}

public class QueueEntry
{
    public string Id { get; set; } = "";
    public int QueueNumber { get; set; }
    public string? PublicId { get; set; }
    public string ServiceDate { get; set; } = "";
    public string Status { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string? BoardedAt { get; set; }
    public string? CancelledAt { get; set; }
    public string PassengerId { get; set; } = "";
    public string BusId { get; set; } = "";
    public QueuePassenger? Passenger { get; set; }
    public QueueBus? Bus { get; set; }
}

public class ComplaintCategory
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Subcategories { get; set; } = "[]";
    public bool Active { get; set; }
    public string CreatedAt { get; set; } = "";
}

public class ComplaintPerson
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Organization { get; set; }
    public string? Role { get; set; }
}

public class ComplaintBus
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string SideNumber { get; set; } = "";
    public string? PlateNumber { get; set; }
    public string? Route { get; set; }
}

public class ComplaintCategoryRef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

public class Investigation
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Summary { get; set; }
    public string? Allegations { get; set; }
    public string? Objectives { get; set; }
    public string? Activities { get; set; }
    public string? PassengerInterview { get; set; }
    public string? DriverExplanation { get; set; }
    public string? WitnessInfo { get; set; }
    public string? EvidenceCollected { get; set; }
    public string? Findings { get; set; }
    public string? Conclusion { get; set; }
    public string? Recommendations { get; set; }
    public string Status { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
}

public class DriverResponseItem
{
    public string Id { get; set; } = "";
    public string Explanation { get; set; } = "";
    public string CreatedAt { get; set; } = "";
}

public class ComplaintAttachment
{
    public string Id { get; set; } = "";
    public string FileUrl { get; set; } = "";
    public string FileName { get; set; } = "";
    public string FileType { get; set; } = "";
    public string CreatedAt { get; set; } = "";
}

public class ComplaintFeedback
{
    public string Id { get; set; } = "";
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public string CreatedAt { get; set; } = "";
}

public class StatusHistoryItem
{
    public string Id { get; set; } = "";
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = "";
    public string? Note { get; set; }
    public string CreatedAt { get; set; } = "";
    public object? ChangedBy { get; set; }
}

public class Complaint
{
    public string Id { get; set; } = "";
    public string ComplaintNumber { get; set; } = "";
    public string Pin { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public string? IncidentDate { get; set; }
    public string? IncidentTime { get; set; }
    public string? Location { get; set; }
    public string? Route { get; set; }
    public string Severity { get; set; } = "";
    public string Priority { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Resolution { get; set; }
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
    public string PassengerId { get; set; } = "";
    public string? BusId { get; set; }
    public string? DriverId { get; set; }
    public string CategoryId { get; set; } = "";
    public string? AssignedToId { get; set; }
    public ComplaintPerson? Passenger { get; set; }
    public ComplaintBus? Bus { get; set; }
    public ComplaintPerson? Driver { get; set; }
    public ComplaintCategoryRef? Category { get; set; }
    public ComplaintPerson? AssignedTo { get; set; }
    public List<Investigation> Investigations { get; set; } = new();
    public List<DriverResponseItem> DriverResponses { get; set; } = new();
    public ComplaintFeedback? Feedback { get; set; }
    public List<ComplaintAttachment> Attachments { get; set; } = new();
    public List<StatusHistoryItem> StatusHistory { get; set; } = new();
}

public class ComplaintSummary
{
    public int Total { get; set; }
    public int Submitted { get; set; }
    public int UnderReview { get; set; }
    public int UnderInvestigation { get; set; }
    public int Resolved { get; set; }
    public int Rejected { get; set; }
    public int Escalated { get; set; }
    public List<CategoryCount> ByCategory { get; set; } = new();
}

public class CategoryCount
{
    public string Name { get; set; } = "";
    public int Count { get; set; }
}

public class TrackedComplaint
{
    public string ComplaintNumber { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Category { get; set; }
    public TrackBus? Bus { get; set; }
    public string CreatedAt { get; set; } = "";
    public string? Resolution { get; set; }
    public List<TrackHistory> History { get; set; } = new();
}

public class TrackBus
{
    public string SideNumber { get; set; } = "";
    public string Name { get; set; } = "";
    public string Route { get; set; } = "";
}

public class TrackHistory
{
    public string ToStatus { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string? Note { get; set; }
}

public class AppNotification
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public bool Read { get; set; }
    public string CreatedAt { get; set; } = "";
}

public class StaffUser
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Organization { get; set; } = "";
    public string Role { get; set; } = "";
    public string Status { get; set; } = "";
    public string CreatedAt { get; set; } = "";
}

public class StatusCounts
{
    public int Total { get; set; }
    public int Waiting { get; set; }
    public int Boarding { get; set; }
    public int Boarded { get; set; }
    public int Cancelled { get; set; }
}

public class ReportDay : StatusCounts
{
    public string Date { get; set; } = "";
}

public class ReportBus : StatusCounts
{
    public string BusId { get; set; } = "";
    public string Name { get; set; } = "";
    public string SideNumber { get; set; } = "";
}

public class QueueReport
{
    public string Period { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public StatusCounts Totals { get; set; } = new();
    public List<ReportDay> ByDay { get; set; } = new();
    public List<ReportBus> ByBus { get; set; } = new();
}

public class Announcement
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? PhotoUrl { get; set; }
    public string CreatedAt { get; set; } = "";
    public string? CreatedByName { get; set; }
    public int LikeCount { get; set; }
    public int CommentCount { get; set; }
    public bool LikedByMe { get; set; }
}

public class AnnouncementComment
{
    public string Id { get; set; } = "";
    public string UserId { get; set; } = "";
    public string Text { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public string? UserName { get; set; }
}

public class PublicBusIdRequest
{
    public string Id { get; set; } = "";
    public string RequestNumber { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Institution { get; set; } = "";
    public string Reason { get; set; } = "";
    public string? AttachmentUrl { get; set; }
    public string Status { get; set; } = "";
    public DateTime? AppointmentDate { get; set; }
    public string? AppointmentTime { get; set; }
    public string? AppointmentLocation { get; set; }
    public string CreatedAt { get; set; } = "";
    public string? ApprovedByName { get; set; }
    public string? RecordOfficerName { get; set; }
}

public class PublicServiceReport
{
    public string Id { get; set; } = "";
    public string ReportNumber { get; set; } = "";
    public string ReportType { get; set; } = "";
    public string FullName { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public string? PublicBusId { get; set; }
    public string InstitutionName { get; set; } = "";
    public string? Location { get; set; }
    public string Description { get; set; } = "";
    public string? AttachmentUrl { get; set; }
    public string Status { get; set; } = "";
    public string? InvestigationNote { get; set; }
    public string? Resolution { get; set; }
    public string? AppointmentDate { get; set; }
    public string? AppointmentTime { get; set; }
    public string? AppointmentLocation { get; set; }
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
}
