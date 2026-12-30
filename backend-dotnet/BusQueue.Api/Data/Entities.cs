namespace BusQueue.Api.Data;

public enum UserRole { SUPER_ADMIN, ADMIN, PASSENGER, DRIVER, COMPLAINTS_OFFICER, COMPLAINTS_MANAGER, ORG_HEAD, RECORD_OFFICER, SITE_ADMIN, TRANSPORT_MANAGER }
public enum UserStatus { ACTIVE, INACTIVE, SUSPENDED }
public enum QueueStatus { WAITING, BOARDING, BOARDED, CANCELLED, EXPIRED }
public enum BusType { STANDARD, MINIBUS, COACH, OTHER }
public enum ComplaintStatus { SUBMITTED, UNDER_REVIEW, ACCEPTED, REJECTED, ASSIGNED, UNDER_INVESTIGATION, AWAITING_DRIVER_RESPONSE, AWAITING_PASSENGER_INFORMATION, INVESTIGATION_COMPLETED, RETURNED_FOR_REVISION, ESCALATED, RESOLVED, CLOSED, REOPENED }
public enum ComplaintSeverity { CRITICAL, HIGH, MEDIUM, LOW }
public enum ComplaintPriority { URGENT, HIGH, NORMAL, LOW }
public enum InvestigationStatus { DRAFT, SUBMITTED, APPROVED, RETURNED }

public class StoredFile
{
    public string Id { get; set; } = "";
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public DateTime CreatedAt { get; set; }
}

public class User
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Organization { get; set; } = "";
    public string? Gender { get; set; }
    public string? PhoneNumber { get; set; }
    public string? PhotoUrl { get; set; }
    public string? InstitutionPhotoUrl { get; set; }
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public UserStatus Status { get; set; }
    public Guid? AssignedBusId { get; set; }
    public Guid? AssignedSiteAdminId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Bus
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string SideNumber { get; set; } = "";
    public string PlateNumber { get; set; } = "";
    public BusType BusType { get; set; }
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
    public DateOnly? InsuranceExpiryDate { get; set; }
    public DateOnly? InspectionDate { get; set; }
    public int? CurrentMileage { get; set; }
    public string? OperationalStatus { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public enum DriverStatus { ACTIVE, INACTIVE, ON_DUTY, OFF_DUTY, ON_LEAVE, SUSPENDED, RETIRED }
public enum AccidentStatus { REPORTED, UNDER_INVESTIGATION, PENDING_INSURANCE, PENDING_REPAIR, RESOLVED, CLOSED }
public enum DeploymentStatus { SCHEDULED, ASSIGNED, DISPATCHED, IN_PROGRESS, COMPLETED, CANCELLED }
public enum BusOperationalStatus { AVAILABLE, ASSIGNED, ON_ROUTE, UNDER_MAINTENANCE, OUT_OF_SERVICE, ACCIDENT_DAMAGED, RETIRED }

public class Driver
{
    public Guid Id { get; set; }
    public string DriverNumber { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Gender { get; set; }
    public string Phone { get; set; } = "";
    public string? Address { get; set; }
    public string? LicenseNumber { get; set; }
    public string? LicenseCategory { get; set; }
    public DateOnly? LicenseExpiryDate { get; set; }
    public DateOnly? EmploymentDate { get; set; }
    public string? PhotoUrl { get; set; }
    public DriverStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Accident
{
    public Guid Id { get; set; }
    public string AccidentNumber { get; set; } = "";
    public Guid BusId { get; set; }
    public Guid? DriverId { get; set; }
    public DateOnly AccidentDate { get; set; }
    public string? AccidentTime { get; set; }
    public string Location { get; set; } = "";
    public string? Description { get; set; }
    public string? AccidentType { get; set; }
    public string? InjuryInfo { get; set; }
    public string? PropertyDamage { get; set; }
    public decimal? EstimatedCost { get; set; }
    public string? PoliceReport { get; set; }
    public string? EvidenceUrl { get; set; }
    public AccidentStatus Status { get; set; }
    public string? InvestigationResult { get; set; }
    public string? Resolution { get; set; }
    public Guid? InvestigatorId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Bus? Bus { get; set; }
    public Driver? Driver { get; set; }
    public User? Investigator { get; set; }
}

public class Deployment
{
    public Guid Id { get; set; }
    public DateOnly DeploymentDate { get; set; }
    public Guid DriverId { get; set; }
    public Guid BusId { get; set; }
    public string? Destination { get; set; }
    public string? ServiceLocation { get; set; }
    public string? DepartureTime { get; set; }
    public string? ReturnTime { get; set; }
    public string? DutyType { get; set; }
    public DeploymentStatus Status { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Driver? Driver { get; set; }
    public Bus? Bus { get; set; }
}

public class QueueEntry
{
    public Guid Id { get; set; }
    public int QueueNumber { get; set; }
    public string? PublicId { get; set; }
    public DateOnly ServiceDate { get; set; }
    public QueueStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? BoardedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid PassengerId { get; set; }
    public Guid BusId { get; set; }
    public Guid? CreatedById { get; set; }

    public User? Passenger { get; set; }
    public Bus? Bus { get; set; }
}

public class ComplaintCategory
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Subcategories { get; set; } = "[]";
    public bool Active { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Complaint
{
    public Guid Id { get; set; }
    public string ComplaintNumber { get; set; } = "";
    public string Pin { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime? IncidentDate { get; set; }
    public string? IncidentTime { get; set; }
    public string? Location { get; set; }
    public string? Route { get; set; }
    public ComplaintSeverity Severity { get; set; }
    public ComplaintPriority Priority { get; set; }
    public ComplaintStatus Status { get; set; }
    public string? Resolution { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid PassengerId { get; set; }
    public Guid? BusId { get; set; }
    public Guid? DriverId { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? AssignedToId { get; set; }

    public User? Passenger { get; set; }
    public Bus? Bus { get; set; }
    public User? Driver { get; set; }
    public ComplaintCategory? Category { get; set; }
    public User? AssignedTo { get; set; }
    public List<ComplaintAttachment> Attachments { get; set; } = new();
    public List<ComplaintStatusHistory> StatusHistory { get; set; } = new();
    public List<ComplaintInvestigation> Investigations { get; set; } = new();
    public List<DriverResponse> DriverResponses { get; set; } = new();
    public ComplaintFeedback? Feedback { get; set; }
}

public class ComplaintAttachment
{
    public Guid Id { get; set; }
    public string FileUrl { get; set; } = "";
    public string FileName { get; set; } = "";
    public string FileType { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public Guid ComplaintId { get; set; }
    public Guid? UploadedById { get; set; }
    public Complaint? Complaint { get; set; }
}

public class ComplaintStatusHistory
{
    public Guid Id { get; set; }
    public ComplaintStatus? FromStatus { get; set; }
    public ComplaintStatus ToStatus { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid ComplaintId { get; set; }
    public Guid? ChangedById { get; set; }
    public Complaint? Complaint { get; set; }
    public User? ChangedBy { get; set; }
}

public class ComplaintInvestigation
{
    public Guid Id { get; set; }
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
    public InvestigationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid ComplaintId { get; set; }
    public Guid? InvestigatorId { get; set; }
    public Complaint? Complaint { get; set; }
    public User? Investigator { get; set; }
}

public class DriverResponse
{
    public Guid Id { get; set; }
    public string Explanation { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public Guid ComplaintId { get; set; }
    public Guid DriverId { get; set; }
    public Complaint? Complaint { get; set; }
    public User? Driver { get; set; }
}

public class Notification
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public bool Read { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
}

public class ComplaintFeedback
{
    public Guid Id { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid ComplaintId { get; set; }
    public Guid PassengerId { get; set; }
    public Complaint? Complaint { get; set; }
    public User? Passenger { get; set; }
}

public class Announcement
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? PhotoUrl { get; set; }
    public bool Active { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid CreatedById { get; set; }
    public User? CreatedBy { get; set; }
}

public class AnnouncementLike
{
    public Guid Id { get; set; }
    public Guid AnnouncementId { get; set; }
    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public Announcement? Announcement { get; set; }
    public User? User { get; set; }
}

public class AnnouncementComment
{
    public Guid Id { get; set; }
    public Guid AnnouncementId { get; set; }
    public Guid UserId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public Announcement? Announcement { get; set; }
    public User? User { get; set; }
}

public enum PublicBusIdRequestStatus { PENDING_ORG_HEAD, PENDING_RECORD_OFFICER, APPOINTMENT_SET, COMPLETED, REJECTED }

public class PublicBusIdRequest
{
    public Guid Id { get; set; }
    public string RequestNumber { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Institution { get; set; } = "";
    public string Reason { get; set; } = "";
    public string? AttachmentUrl { get; set; }
    public PublicBusIdRequestStatus Status { get; set; }
    public DateTime? AppointmentDate { get; set; }
    public string? AppointmentTime { get; set; }
    public string? AppointmentLocation { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? ApprovedById { get; set; }
    public Guid? RecordOfficerId { get; set; }
    public User? ApprovedBy { get; set; }
    public User? RecordOfficer { get; set; }
}

public enum PublicServiceReportStatus
{
    SUBMITTED,
    UNDER_REVIEW,
    IN_PROGRESS,
    APPOINTMENT,
    RESOLVED,
    REJECTED,
    CLOSED
}

public class PublicServiceReport
{
    public Guid Id { get; set; }
    public string ReportNumber { get; set; } = "";
    public string ReportType { get; set; } = "";
    public string FullName { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public string? PublicBusId { get; set; }
    public string InstitutionName { get; set; } = "";
    public string? Location { get; set; }
    public string Description { get; set; } = "";
    public string? AttachmentUrl { get; set; }
    public PublicServiceReportStatus Status { get; set; }
    public string? InvestigationNote { get; set; }
    public string? Resolution { get; set; }
    public DateTime? AppointmentDate { get; set; }
    public string? AppointmentTime { get; set; }
    public string? AppointmentLocation { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class PushSubscription
{
    public Guid Id { get; set; }
    public string Endpoint { get; set; } = "";
    public string P256dh { get; set; } = "";
    public string Auth { get; set; } = "";
    public Guid? UserId { get; set; }
    public DateTime CreatedAt { get; set; }
}
