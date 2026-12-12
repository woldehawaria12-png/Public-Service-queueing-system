using BusQueue.Api.Complaints;
using BusQueue.Api.Data;
using Xunit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusQueue.Api.Tests;

public class ComplaintsTests
{
    private static ComplaintsController NewController(AppDbContext db, FakeNotifications notif, FakeStorage storage)
        => new(db, notif, storage);

    private static async Task<(ComplaintsController ctrl, Complaint complaint, User passenger, ComplaintCategory cat)> SeedComplaint(AppDbContext db, FakeNotifications notif, FakeStorage storage, ComplaintStatus status = ComplaintStatus.SUBMITTED)
    {
        var passenger = TestDb.MakeUser(UserRole.PASSENGER, "0911111111");
        var cat = TestDb.MakeCategory();
        db.Users.Add(passenger);
        db.ComplaintCategories.Add(cat);
        await db.SaveChangesAsync();
        var complaint = TestDb.MakeComplaint(passenger, cat, status: status);
        db.Complaints.Add(complaint);
        await db.SaveChangesAsync();
        var ctrl = NewController(db, notif, storage);
        TestDb.SetUser(ctrl, passenger.Id, UserRole.PASSENGER);
        return (ctrl, complaint, passenger, cat);
    }

    [Fact]
    public async Task Passenger_Cannot_View_Others_Complaint()
    {
        var db = TestDb.Create();
        var (ctrl, complaint, _, _) = await SeedComplaint(db, new FakeNotifications(), new FakeStorage());
        var other = TestDb.MakeUser(UserRole.PASSENGER, "0911222222");
        db.Users.Add(other);
        await db.SaveChangesAsync();
        TestDb.SetUser(ctrl, other.Id, UserRole.PASSENGER);

        var result = await ctrl.GetOne(complaint.Id, CancellationToken.None);
        Assert.IsType<ObjectResult>(result);
        Assert.Equal(403, ((ObjectResult)result).StatusCode);
    }

    [Fact]
    public async Task Passenger_Can_View_Own_Complaint()
    {
        var db = TestDb.Create();
        var (ctrl, complaint, passenger, _) = await SeedComplaint(db, new FakeNotifications(), new FakeStorage());
        TestDb.SetUser(ctrl, passenger.Id, UserRole.PASSENGER);

        var result = await ctrl.GetOne(complaint.Id, CancellationToken.None);
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task Manager_Can_Set_Resolved_Status()
    {
        var db = TestDb.Create();
        var notif = new FakeNotifications();
        var (ctrl, complaint, passenger, _) = await SeedComplaint(db, notif, new FakeStorage());
        var manager = TestDb.MakeUser(UserRole.COMPLAINTS_MANAGER, "0911333333");
        db.Users.Add(manager);
        await db.SaveChangesAsync();
        TestDb.SetUser(ctrl, manager.Id, UserRole.COMPLAINTS_MANAGER);

        var result = await ctrl.UpdateStatus(complaint.Id, new UpdateStatusRequest { Status = "RESOLVED", Resolution = "Fixed." }, CancellationToken.None);
        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(ComplaintStatus.RESOLVED, (await db.Complaints.FindAsync(complaint.Id))!.Status);
        Assert.Contains(notif.Sent, n => n.UserId == passenger.Id);
    }

    [Fact]
    public async Task Officer_Cannot_Set_Resolved_Status()
    {
        var db = TestDb.Create();
        var (ctrl, complaint, _, _) = await SeedComplaint(db, new FakeNotifications(), new FakeStorage());
        var officer = TestDb.MakeUser(UserRole.COMPLAINTS_OFFICER, "0911444444");
        db.Users.Add(officer);
        await db.SaveChangesAsync();
        TestDb.SetUser(ctrl, officer.Id, UserRole.COMPLAINTS_OFFICER);

        var result = await ctrl.UpdateStatus(complaint.Id, new UpdateStatusRequest { Status = "RESOLVED" }, CancellationToken.None);
        Assert.IsType<ObjectResult>(result);
        Assert.Equal(403, ((ObjectResult)result).StatusCode);
    }

    [Fact]
    public async Task Reject_Requires_Note()
    {
        var db = TestDb.Create();
        var (ctrl, complaint, _, _) = await SeedComplaint(db, new FakeNotifications(), new FakeStorage());
        var manager = TestDb.MakeUser(UserRole.COMPLAINTS_MANAGER, "0911555555");
        db.Users.Add(manager);
        await db.SaveChangesAsync();
        TestDb.SetUser(ctrl, manager.Id, UserRole.COMPLAINTS_MANAGER);

        var result = await ctrl.UpdateStatus(complaint.Id, new UpdateStatusRequest { Status = "REJECTED" }, CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Driver_Can_Only_Respond_To_Own_Complaint()
    {
        var db = TestDb.Create();
        var notif = new FakeNotifications();
        var passenger = TestDb.MakeUser(UserRole.PASSENGER, "0911666666");
        var driver = TestDb.MakeUser(UserRole.DRIVER, "0911777777");
        var otherDriver = TestDb.MakeUser(UserRole.DRIVER, "0911888888");
        var cat = TestDb.MakeCategory();
        db.Users.AddRange(passenger, driver, otherDriver);
        db.ComplaintCategories.Add(cat);
        await db.SaveChangesAsync();
        var complaint = TestDb.MakeComplaint(passenger, cat, driver: driver, status: ComplaintStatus.AWAITING_DRIVER_RESPONSE);
        db.Complaints.Add(complaint);
        await db.SaveChangesAsync();

        var ctrl = NewController(db, notif, new FakeStorage());
        TestDb.SetUser(ctrl, otherDriver.Id, UserRole.DRIVER);
        var denied = await ctrl.DriverResponse(complaint.Id, new DriverResponseRequest { Explanation = "Not mine." }, CancellationToken.None);
        Assert.IsType<ObjectResult>(denied);
        Assert.Equal(403, ((ObjectResult)denied).StatusCode);

        TestDb.SetUser(ctrl, driver.Id, UserRole.DRIVER);
        var ok = await ctrl.DriverResponse(complaint.Id, new DriverResponseRequest { Explanation = "This is my explanation." }, CancellationToken.None);
        Assert.IsType<OkObjectResult>(ok);
        Assert.Equal(ComplaintStatus.UNDER_INVESTIGATION, (await db.Complaints.FindAsync(complaint.Id))!.Status);
    }

    [Fact]
    public async Task Track_Requires_Correct_Pin()
    {
        var db = TestDb.Create();
        var (ctrl, complaint, _, _) = await SeedComplaint(db, new FakeNotifications(), new FakeStorage());
        // Track is anonymous — no user needed.
        var bad = await ctrl.Track(complaint.ComplaintNumber, "000000", CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(bad);

        var good = await ctrl.Track(complaint.ComplaintNumber, "123456", CancellationToken.None);
        Assert.IsType<OkObjectResult>(good);
    }

    [Fact]
    public async Task Feedback_Only_After_Resolution()
    {
        var db = TestDb.Create();
        var (ctrl, complaint, passenger, _) = await SeedComplaint(db, new FakeNotifications(), new FakeStorage(), ComplaintStatus.SUBMITTED);
        TestDb.SetUser(ctrl, passenger.Id, UserRole.PASSENGER);

        var early = await ctrl.Feedback(complaint.Id, new FeedbackRequest { Rating = 5 }, CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(early);

        complaint.Status = ComplaintStatus.RESOLVED;
        await db.SaveChangesAsync();
        var ok = await ctrl.Feedback(complaint.Id, new FeedbackRequest { Rating = 5, Comment = "Great" }, CancellationToken.None);
        Assert.IsType<OkObjectResult>(ok);
    }

    [Fact]
    public async Task Submit_With_CategoryId_Creates_Complaint()
    {
        var db = TestDb.Create();
        var notif = new FakeNotifications();
        var passenger = TestDb.MakeUser(UserRole.PASSENGER, "0911999999");
        var manager = TestDb.MakeUser(UserRole.COMPLAINTS_MANAGER, "0911888777");
        var cat = TestDb.MakeCategory();
        db.Users.AddRange(passenger, manager);
        db.ComplaintCategories.Add(cat);
        await db.SaveChangesAsync();

        var ctrl = NewController(db, notif, new FakeStorage());
        TestDb.SetUser(ctrl, passenger.Id, UserRole.PASSENGER);
        var result = await ctrl.Submit(new CreateComplaintRequest
        {
            CategoryId = cat.Id, Subject = "Bad service", Description = "The bus was very late today."
        }, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(1, await db.Complaints.CountAsync());
        Assert.Contains(notif.SentMany, n => n.UserIds.Any());
    }
}
