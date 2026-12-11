using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Demo.Controllers;

[Authorize(Roles = "student,public")]
public class HistoryController(DB db, Helper hp) : Controller
{
    // GET: History/Index?tab=upcoming or past
    public IActionResult Index(string? tab)
    {
        // Only the logged-in user's bookings
        var m = db.Bookings
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .Where(b => b.MemberEmail == User.Identity!.Name)
                  .ToList();

        // Upcoming: soonest first. Past: everything else, latest first.
        var upcoming = m.Where(IsUpcoming).OrderBy(FirstStart).ToList();
        var past = m.Where(b => !IsUpcoming(b)).OrderByDescending(FirstStart).ToList();

        ViewBag.Tab = tab == "past" ? "past" : "upcoming";
        ViewBag.UpcomingCount = upcoming.Count;
        ViewBag.PastCount = past.Count;

        return View(tab == "past" ? past : upcoming);
    }

    // GET: History/Detail/{id}
    public IActionResult Detail(int id)
    {
        // Only the logged-in user's own booking
        var b = db.Bookings
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .ThenInclude(f => f.Category)
                  .Include(b => b.Payment)
                  .FirstOrDefault(b => b.Id == id && b.MemberEmail == User.Identity!.Name);

        if (b == null) return NotFound();

        // Upcoming bookings show a Cancel button, or the reason they cannot be cancelled
        ViewBag.IsUpcoming = IsUpcoming(b);
        ViewBag.CancelError = CancelError(b);

        // The pop-up loads only the details, the URL on its own shows a full page
        if (Request.IsAjax()) return PartialView("_Detail", b);

        return View(b);
    }

    // Status label and its colour class, used by the views
    public static (string Label, string Colour) StatusOf(Booking b)
    {
        if (b.Status == "Cancelled") return ("Cancelled", "cancelled");
        if (b.Status == "Pending") return b.HoldExpiresAt > DateTime.Now ? ("Awaiting payment", "awaiting") : ("Expired", "expired");

        return b.CheckedInAt != null ? ("Checked in", "checked") : ("Confirmed", "confirmed");
    }

    // When the booking's first slot starts
    private DateTime FirstStart(Booking b)
    {
        return b.BookingSlots.Min(bs => bs.TimeSlot.Date.ToDateTime(bs.TimeSlot.StartTime));
    }

    // Not cancelled, not an expired hold, and the last slot has not ended
    private bool IsUpcoming(Booking b)
    {
        if (b.Status == "Cancelled") return false;
        if (b.Status == "Pending" && !(b.HoldExpiresAt > DateTime.Now)) return false;

        return b.BookingSlots.Max(bs => bs.TimeSlot.Date.ToDateTime(bs.TimeSlot.EndTime)) > DateTime.Now;
    }

    // Return error message, or "" if the booking can be cancelled
    private string CancelError(Booking b)
    {
        // The booking starts when its first slot (in time order) starts
        var slot = b.BookingSlots.OrderBy(bs => bs.TimeSlot.StartTime).First().TimeSlot;
        var start = slot.Date.ToDateTime(slot.StartTime);

        if (b.Status != "Pending" && b.Status != "Confirmed")
        {
            return "This booking cannot be cancelled.";
        }

        if (b.CheckedInAt != null)
        {
            return "This booking cannot be cancelled because it is checked in.";
        }

        if (start <= DateTime.Now)
        {
            return "This booking cannot be cancelled because it has started.";
        }

        // Public users: up to 24 hours before the slot. Students: any time before it starts.
        if (User.IsInRole("public") && start < DateTime.Now.AddHours(24))
        {
            return "Public bookings can only be cancelled at least 24 hours before the start.";
        }

        return "";
    }

    // POST: History/Cancel/{id}
    [HttpPost]
    public IActionResult Cancel(int id)
    {
        var b = db.Bookings
                  .Include(b => b.BookingSlots)
                  .ThenInclude(bs => bs.TimeSlot)
                  .ThenInclude(s => s.Facility)
                  .Include(b => b.User)
                  .Include(b => b.Payment)
                  .FirstOrDefault(b => b.Id == id && b.MemberEmail == User.Identity!.Name);

        if (b == null)
        {
            TempData["Info"] = "Booking not found.";
            return RedirectToAction("Index");
        }

        var error = CancelError(b);

        if (error != "")
        {
            TempData["Info"] = error;
            return RedirectToAction("Index");
        }

        b.Status = "Cancelled";
        b.HoldExpiresAt = null;

        if (b.Payment?.Status == "Paid")
        {
            // An admin refunds outside the system and marks it refunded
            b.RefundStatus = "RefundDue";
        }

        db.SaveChanges();

        TempData["Info"] = "Booking cancelled.";

        if (!hp.SendCancelEmail(b, "you"))
        {
            TempData["Info"] += " The email could not be sent.";
        }

        return Redirect("/History?tab=past");
    }
}
