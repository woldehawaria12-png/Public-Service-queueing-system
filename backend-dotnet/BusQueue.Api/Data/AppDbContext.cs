using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<QueueEntry> Queues => Set<QueueEntry>();
    public DbSet<ComplaintCategory> ComplaintCategories => Set<ComplaintCategory>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<ComplaintAttachment> ComplaintAttachments => Set<ComplaintAttachment>();
    public DbSet<ComplaintStatusHistory> ComplaintStatusHistories => Set<ComplaintStatusHistory>();
    public DbSet<ComplaintInvestigation> ComplaintInvestigations => Set<ComplaintInvestigation>();
    public DbSet<DriverResponse> DriverResponses => Set<DriverResponse>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ComplaintFeedback> ComplaintFeedbacks => Set<ComplaintFeedback>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AnnouncementLike> AnnouncementLikes => Set<AnnouncementLike>();
    public DbSet<AnnouncementComment> AnnouncementComments => Set<AnnouncementComment>();
    public DbSet<PublicServiceReport> PublicServiceReports => Set<PublicServiceReport>();
    public DbSet<PublicBusIdRequest> PublicBusIdRequests => Set<PublicBusIdRequest>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<Driver> Drivers => Set<Driver>();
    public DbSet<Accident> Accidents => Set<Accident>();
    public DbSet<Deployment> Deployments => Set<Deployment>();
    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // Map to the existing Prisma-managed tables (same database, no migrations).
        mb.Entity<User>(e =>
        {
            e.ToTable("User");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.FullName).HasColumnName("fullName");
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(20);
            e.Property(x => x.Organization).HasColumnName("organization");
            e.Property(x => x.Gender).HasColumnName("gender").HasMaxLength(20);
            e.Property(x => x.PhoneNumber).HasColumnName("phoneNumber").HasMaxLength(20);
            e.Property(x => x.PhotoUrl).HasColumnName("photoUrl");
            e.Property(x => x.InstitutionPhotoUrl).HasColumnName("institutionPhotoUrl");
            e.Property(x => x.PasswordHash).HasColumnName("passwordHash");
            e.Property(x => x.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.AssignedBusId).HasColumnName("assignedBusId").HasColumnType("uuid");
            e.Property(x => x.AssignedSiteAdminId).HasColumnName("assignedSiteAdminId").HasColumnType("uuid");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
        });

        mb.Entity<Bus>(e =>
        {
            e.ToTable("Bus");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.Name).HasColumnName("name");
            e.Property(x => x.SideNumber).HasColumnName("sideNumber").HasMaxLength(4);
            e.Property(x => x.PlateNumber).HasColumnName("plateNumber");
            e.Property(x => x.BusType).HasColumnName("busType").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Direction).HasColumnName("direction").HasMaxLength(10);
            e.Property(x => x.Route).HasColumnName("route");
            e.Property(x => x.StartLocation).HasColumnName("startLocation");
            e.Property(x => x.Destination).HasColumnName("destination");
            e.Property(x => x.Capacity).HasColumnName("capacity");
            e.Property(x => x.DriverFullName).HasColumnName("driverFullName");
            e.Property(x => x.DriverPhone).HasColumnName("driverPhone").HasMaxLength(20);
            e.Property(x => x.Active).HasColumnName("active");
            e.Property(x => x.Model).HasColumnName("model");
            e.Property(x => x.Manufacturer).HasColumnName("manufacturer");
            e.Property(x => x.ManufacturingYear).HasColumnName("manufacturingYear");
            e.Property(x => x.FuelType).HasColumnName("fuelType").HasMaxLength(20);
            e.Property(x => x.InsuranceExpiryDate).HasColumnName("insuranceExpiryDate").HasColumnType("date");
            e.Property(x => x.InspectionDate).HasColumnName("inspectionDate").HasColumnType("date");
            e.Property(x => x.CurrentMileage).HasColumnName("currentMileage");
            e.Property(x => x.OperationalStatus).HasColumnName("operationalStatus").HasMaxLength(30);
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
        });

        mb.Entity<Driver>(e =>
        {
            e.ToTable("Driver");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.DriverNumber).HasColumnName("driverNumber");
            e.Property(x => x.FullName).HasColumnName("fullName");
            e.Property(x => x.Gender).HasColumnName("gender").HasMaxLength(10);
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(20);
            e.Property(x => x.Address).HasColumnName("address");
            e.Property(x => x.LicenseNumber).HasColumnName("licenseNumber");
            e.Property(x => x.LicenseCategory).HasColumnName("licenseCategory").HasMaxLength(10);
            e.Property(x => x.LicenseExpiryDate).HasColumnName("licenseExpiryDate").HasColumnType("date");
            e.Property(x => x.EmploymentDate).HasColumnName("employmentDate").HasColumnType("date");
            e.Property(x => x.PhotoUrl).HasColumnName("photoUrl");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
            e.HasIndex(x => x.DriverNumber).IsUnique();
        });

        mb.Entity<Accident>(e =>
        {
            e.ToTable("Accident");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.AccidentNumber).HasColumnName("accidentNumber");
            e.Property(x => x.BusId).HasColumnName("busId").HasColumnType("uuid");
            e.Property(x => x.DriverId).HasColumnName("driverId").HasColumnType("uuid");
            e.Property(x => x.AccidentDate).HasColumnName("accidentDate").HasColumnType("date");
            e.Property(x => x.AccidentTime).HasColumnName("accidentTime").HasMaxLength(10);
            e.Property(x => x.Location).HasColumnName("location");
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.AccidentType).HasColumnName("accidentType").HasMaxLength(50);
            e.Property(x => x.InjuryInfo).HasColumnName("injuryInfo");
            e.Property(x => x.PropertyDamage).HasColumnName("propertyDamage");
            e.Property(x => x.EstimatedCost).HasColumnName("estimatedCost").HasColumnType("numeric(12,2)");
            e.Property(x => x.PoliceReport).HasColumnName("policeReport");
            e.Property(x => x.EvidenceUrl).HasColumnName("evidenceUrl");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.InvestigationResult).HasColumnName("investigationResult");
            e.Property(x => x.Resolution).HasColumnName("resolution");
            e.Property(x => x.InvestigatorId).HasColumnName("investigatorId").HasColumnType("uuid");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
            e.HasOne(x => x.Bus).WithMany().HasForeignKey(x => x.BusId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Driver).WithMany().HasForeignKey(x => x.DriverId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Investigator).WithMany().HasForeignKey(x => x.InvestigatorId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.AccidentNumber).IsUnique();
        });

        mb.Entity<Deployment>(e =>
        {
            e.ToTable("Deployment");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.DeploymentDate).HasColumnName("deploymentDate").HasColumnType("date");
            e.Property(x => x.DriverId).HasColumnName("driverId").HasColumnType("uuid");
            e.Property(x => x.BusId).HasColumnName("busId").HasColumnType("uuid");
            e.Property(x => x.Destination).HasColumnName("destination");
            e.Property(x => x.ServiceLocation).HasColumnName("serviceLocation");
            e.Property(x => x.DepartureTime).HasColumnName("departureTime").HasMaxLength(10);
            e.Property(x => x.ReturnTime).HasColumnName("returnTime").HasMaxLength(10);
            e.Property(x => x.DutyType).HasColumnName("dutyType").HasMaxLength(30);
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Remarks).HasColumnName("remarks");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
            e.HasOne(x => x.Driver).WithMany().HasForeignKey(x => x.DriverId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Bus).WithMany().HasForeignKey(x => x.BusId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.DeploymentDate, x.DriverId });
            e.HasIndex(x => new { x.DeploymentDate, x.BusId });
        });

        mb.Entity<QueueEntry>(e =>
        {
            e.ToTable("Queue");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.QueueNumber).HasColumnName("queueNumber");
            e.Property(x => x.PublicId).HasColumnName("publicId");
            e.Property(x => x.ServiceDate).HasColumnName("serviceDate").HasColumnType("date");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
            e.Property(x => x.BoardedAt).HasColumnName("boardedAt");
            e.Property(x => x.CancelledAt).HasColumnName("cancelledAt");
            e.Property(x => x.PassengerId).HasColumnName("passengerId").HasColumnType("uuid");
            e.Property(x => x.BusId).HasColumnName("busId").HasColumnType("uuid");
            e.Property(x => x.CreatedById).HasColumnName("createdById").HasColumnType("uuid");
            e.HasOne(x => x.Passenger).WithMany().HasForeignKey(x => x.PassengerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Bus).WithMany().HasForeignKey(x => x.BusId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.BusId, x.ServiceDate, x.QueueNumber }).IsUnique();
        });

        mb.Entity<ComplaintCategory>(e =>
        {
            e.ToTable("ComplaintCategory");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.Name).HasColumnName("name");
            e.Property(x => x.Subcategories).HasColumnName("subcategories");
            e.Property(x => x.Active).HasColumnName("active");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
        });

        mb.Entity<Complaint>(e =>
        {
            e.ToTable("Complaint");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.ComplaintNumber).HasColumnName("complaintNumber");
            e.Property(x => x.Pin).HasColumnName("pin").HasMaxLength(6);
            e.Property(x => x.Subject).HasColumnName("subject");
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.IncidentDate).HasColumnName("incidentDate");
            e.Property(x => x.IncidentTime).HasColumnName("incidentTime");
            e.Property(x => x.Location).HasColumnName("location");
            e.Property(x => x.Route).HasColumnName("route");
            e.Property(x => x.Severity).HasColumnName("severity").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Priority).HasColumnName("priority").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(40);
            e.Property(x => x.Resolution).HasColumnName("resolution");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
            e.Property(x => x.PassengerId).HasColumnName("passengerId").HasColumnType("uuid");
            e.Property(x => x.BusId).HasColumnName("busId").HasColumnType("uuid");
            e.Property(x => x.DriverId).HasColumnName("driverId").HasColumnType("uuid");
            e.Property(x => x.CategoryId).HasColumnName("categoryId").HasColumnType("uuid");
            e.Property(x => x.AssignedToId).HasColumnName("assignedToId").HasColumnType("uuid");
            e.HasOne(x => x.Passenger).WithMany().HasForeignKey(x => x.PassengerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Bus).WithMany().HasForeignKey(x => x.BusId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Driver).WithMany().HasForeignKey(x => x.DriverId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.Attachments).WithOne(x => x.Complaint).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.StatusHistory).WithOne(x => x.Complaint).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Investigations).WithOne(x => x.Complaint).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.DriverResponses).WithOne(x => x.Complaint).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Feedback).WithOne(x => x.Complaint).HasForeignKey<ComplaintFeedback>(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<ComplaintAttachment>(e =>
        {
            e.ToTable("ComplaintAttachment");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.FileUrl).HasColumnName("fileUrl");
            e.Property(x => x.FileName).HasColumnName("fileName");
            e.Property(x => x.FileType).HasColumnName("fileType");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.ComplaintId).HasColumnName("complaintId").HasColumnType("uuid");
            e.Property(x => x.UploadedById).HasColumnName("uploadedById").HasColumnType("uuid");
        });

        mb.Entity<ComplaintStatusHistory>(e =>
        {
            e.ToTable("ComplaintStatusHistory");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.FromStatus).HasColumnName("fromStatus").HasConversion<string>().HasMaxLength(40);
            e.Property(x => x.ToStatus).HasColumnName("toStatus").HasConversion<string>().HasMaxLength(40);
            e.Property(x => x.Note).HasColumnName("note");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.ComplaintId).HasColumnName("complaintId").HasColumnType("uuid");
            e.Property(x => x.ChangedById).HasColumnName("changedById").HasColumnType("uuid");
            e.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedById).OnDelete(DeleteBehavior.SetNull);
        });

        mb.Entity<ComplaintInvestigation>(e =>
        {
            e.ToTable("ComplaintInvestigation");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.Title).HasColumnName("title");
            e.Property(x => x.Summary).HasColumnName("summary");
            e.Property(x => x.Allegations).HasColumnName("allegations");
            e.Property(x => x.Objectives).HasColumnName("objectives");
            e.Property(x => x.Activities).HasColumnName("activities");
            e.Property(x => x.PassengerInterview).HasColumnName("passengerInterview");
            e.Property(x => x.DriverExplanation).HasColumnName("driverExplanation");
            e.Property(x => x.WitnessInfo).HasColumnName("witnessInfo");
            e.Property(x => x.EvidenceCollected).HasColumnName("evidenceCollected");
            e.Property(x => x.Findings).HasColumnName("findings");
            e.Property(x => x.Conclusion).HasColumnName("conclusion");
            e.Property(x => x.Recommendations).HasColumnName("recommendations");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
            e.Property(x => x.ComplaintId).HasColumnName("complaintId").HasColumnType("uuid");
            e.Property(x => x.InvestigatorId).HasColumnName("investigatorId").HasColumnType("uuid");
            e.HasOne(x => x.Investigator).WithMany().HasForeignKey(x => x.InvestigatorId).OnDelete(DeleteBehavior.SetNull);
        });

        mb.Entity<DriverResponse>(e =>
        {
            e.ToTable("DriverResponse");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.Explanation).HasColumnName("explanation");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.ComplaintId).HasColumnName("complaintId").HasColumnType("uuid");
            e.Property(x => x.DriverId).HasColumnName("driverId").HasColumnType("uuid");
            e.HasOne(x => x.Driver).WithMany().HasForeignKey(x => x.DriverId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<Notification>(e =>
        {
            e.ToTable("Notification");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.Title).HasColumnName("title");
            e.Property(x => x.Message).HasColumnName("message");
            e.Property(x => x.Link).HasColumnName("link");
            e.Property(x => x.Read).HasColumnName("read");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UserId).HasColumnName("userId").HasColumnType("uuid");
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<PublicServiceReport>(e =>
        {
            e.ToTable("PublicServiceReport");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.ReportNumber).HasColumnName("reportNumber");
            e.Property(x => x.ReportType).HasColumnName("reportType");
            e.Property(x => x.FullName).HasColumnName("fullName");
            e.Property(x => x.PhoneNumber).HasColumnName("phoneNumber").HasMaxLength(20);
            e.Property(x => x.PublicBusId).HasColumnName("publicBusId");
            e.Property(x => x.InstitutionName).HasColumnName("institutionName");
            e.Property(x => x.Location).HasColumnName("location");
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.AttachmentUrl).HasColumnName("attachmentUrl");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.InvestigationNote).HasColumnName("investigationNote");
            e.Property(x => x.Resolution).HasColumnName("resolution");
            e.Property(x => x.AppointmentDate).HasColumnName("appointmentDate");
            e.Property(x => x.AppointmentTime).HasColumnName("appointmentTime");
            e.Property(x => x.AppointmentLocation).HasColumnName("appointmentLocation");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
            e.HasIndex(x => x.ReportNumber).IsUnique();
        });

        mb.Entity<ComplaintFeedback>(e =>
        {
            e.ToTable("ComplaintFeedback");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.Rating).HasColumnName("rating");
            e.Property(x => x.Comment).HasColumnName("comment");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.ComplaintId).HasColumnName("complaintId").HasColumnType("uuid");
            e.Property(x => x.PassengerId).HasColumnName("passengerId").HasColumnType("uuid");
            e.HasOne(x => x.Passenger).WithMany().HasForeignKey(x => x.PassengerId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<Announcement>(e =>
        {
            e.ToTable("Announcement");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.Title).HasColumnName("title");
            e.Property(x => x.Message).HasColumnName("message");
            e.Property(x => x.PhotoUrl).HasColumnName("photoUrl");
            e.Property(x => x.Active).HasColumnName("active");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.CreatedById).HasColumnName("createdById").HasColumnType("uuid");
            e.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.SetNull);
        });

        mb.Entity<AnnouncementLike>(e =>
        {
            e.ToTable("AnnouncementLike");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.AnnouncementId).HasColumnName("announcementId").HasColumnType("uuid");
            e.Property(x => x.UserId).HasColumnName("userId").HasColumnType("uuid");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.HasOne(x => x.Announcement).WithMany().HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.AnnouncementId, x.UserId }).IsUnique();
        });

        mb.Entity<PublicBusIdRequest>(e =>
        {
            e.ToTable("PublicBusIdRequest");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.RequestNumber).HasColumnName("requestNumber");
            e.Property(x => x.FullName).HasColumnName("fullName");
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(20);
            e.Property(x => x.Institution).HasColumnName("institution");
            e.Property(x => x.Reason).HasColumnName("reason");
            e.Property(x => x.AttachmentUrl).HasColumnName("attachmentUrl");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.AppointmentDate).HasColumnName("appointmentDate");
            e.Property(x => x.AppointmentTime).HasColumnName("appointmentTime");
            e.Property(x => x.AppointmentLocation).HasColumnName("appointmentLocation");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.Property(x => x.UpdatedAt).HasColumnName("updatedAt");
            e.Property(x => x.ApprovedById).HasColumnName("approvedById").HasColumnType("uuid");
            e.Property(x => x.RecordOfficerId).HasColumnName("recordOfficerId").HasColumnType("uuid");
            e.HasOne(x => x.ApprovedBy).WithMany().HasForeignKey(x => x.ApprovedById).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.RecordOfficer).WithMany().HasForeignKey(x => x.RecordOfficerId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.RequestNumber).IsUnique();
        });

        mb.Entity<PushSubscription>(e =>
        {
            e.ToTable("PushSubscription");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.Endpoint).HasColumnName("endpoint");
            e.Property(x => x.P256dh).HasColumnName("p256dh");
            e.Property(x => x.Auth).HasColumnName("auth");
            e.Property(x => x.UserId).HasColumnName("userId").HasColumnType("uuid");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.HasIndex(x => x.Endpoint).IsUnique();
        });

        mb.Entity<AnnouncementComment>(e =>
        {
            e.ToTable("AnnouncementComment");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasColumnType("uuid");
            e.Property(x => x.AnnouncementId).HasColumnName("announcementId").HasColumnType("uuid");
            e.Property(x => x.UserId).HasColumnName("userId").HasColumnType("uuid");
            e.Property(x => x.Text).HasColumnName("text");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
            e.HasOne(x => x.Announcement).WithMany().HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.AnnouncementId);
        });

        mb.Entity<StoredFile>(e =>
        {
            e.ToTable("StoredFile");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ContentType).HasColumnName("contentType");
            e.Property(x => x.Data).HasColumnName("data");
            e.Property(x => x.CreatedAt).HasColumnName("createdAt");
        });
    }
}
