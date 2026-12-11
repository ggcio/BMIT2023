using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Demo.Controllers;

[Authorize(Roles = "admin,superAdmin")]
public class TimeSlotController(DB db) : Controller
{
    // GET: TimeSlot/Index
    public IActionResult Index(int? categoryId, int? facilityId, DateOnly? date)
    {
        date ??= DateTime.Today.ToDateOnly();

        ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name", categoryId);
        ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name", facilityId);
        ViewBag.Date = date.Value.ToString("yyyy-MM-dd");

        var slots = db.TimeSlots
                      .Include(s => s.Facility)
                      .Include(s => s.BookingSlots)
                      .ThenInclude(bs => bs.Booking)
                      .Where(s => s.Date == date);

        // One facility, else one category's facilities, else all
        if (facilityId != null)
        {
            slots = slots.Where(s => s.FacilityId == facilityId);
        }
        else if (categoryId != null)
        {
            slots = slots.Where(s => s.Facility.CategoryId == categoryId);
        }

        var m = slots.OrderBy(s => s.Facility.Name)
                     .ThenBy(s => s.StartTime)
                     .ToList();

        // Slot Id -> number of active bookings (Confirmed, or Pending still on hold)
        var now = DateTime.Now;
        ViewBag.Active = m.ToDictionary(
            s => s.Id,
            s => s.BookingSlots.Count(bs => bs.Booking.Status == "Confirmed" ||
                                            (bs.Booking.Status == "Pending" && bs.Booking.HoldExpiresAt > now)));

        return View(m);
    }

    // GET: TimeSlot/Insert
    public IActionResult Insert()
    {
        var vm = new TimeSlotVM
        {
            Date = DateTime.Today.ToDateOnly(),
            StartTime = new TimeOnly(8, 0),
        };

        ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name");
        return View(vm);
    }

    // POST: TimeSlot/Insert
    [HttpPost]
    public IActionResult Insert(TimeSlotVM vm)
    {
        var today = DateTime.Today.ToDateOnly();
        var now = DateTime.Now.ToTimeOnly();

        if (ModelState.IsValid("FacilityId") && !db.Facilities.Any(f => f.Id == vm.FacilityId))
        {
            ModelState.AddModelError("FacilityId", "Invalid Facility.");
        }

        if (ModelState.IsValid("Date") && vm.Date < today)
        {
            ModelState.AddModelError("Date", "Date out of range.");
        }

        if (ModelState.IsValid("StartTime") &&
            (vm.StartTime.Minute != 0 || vm.StartTime.Second != 0 ||
             vm.StartTime.Hour < 8 || vm.StartTime.Hour > 19))
        {
            ModelState.AddModelError("StartTime", "Start Time must be on the hour from 08:00 to 19:00.");
        }

        if (ModelState.IsValid("Date") && ModelState.IsValid("StartTime") &&
            vm.Date == today && vm.StartTime <= now)
        {
            ModelState.AddModelError("StartTime", "Start Time has already passed.");
        }

        if (ModelState.IsValid &&
            db.TimeSlots.Any(s => s.FacilityId == vm.FacilityId && s.Date == vm.Date && s.StartTime == vm.StartTime))
        {
            ModelState.AddModelError("StartTime", "This time slot already exists.");
        }

        if (ModelState.IsValid)
        {
            db.TimeSlots.Add(new()
            {
                FacilityId = vm.FacilityId,
                Date = vm.Date,
                StartTime = vm.StartTime,
                EndTime = vm.StartTime.AddHours(1),
                IsPeak = vm.IsPeak,
            });
            db.SaveChanges();

            TempData["Info"] = "Time slot inserted.";
            return RedirectToAction("Index", new { facilityId = vm.FacilityId, date = vm.Date.ToString("yyyy-MM-dd") });
        }

        ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name");
        return View(vm);
    }

    // GET: TimeSlot/Batch
    public IActionResult Batch()
    {
        var vm = new BatchSlotVM
        {
            StartDate = DateTime.Today.ToDateOnly(),
            EndDate = DateTime.Today.AddDays(29).ToDateOnly(),
        };

        ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name");
        ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name");
        return View(vm);
    }

    // POST: TimeSlot/Batch
    [HttpPost]
    public IActionResult Batch(BatchSlotVM vm)
    {
        var today = DateTime.Today.ToDateOnly();
        var now = DateTime.Now.ToTimeOnly();

        if (ModelState.IsValid("StartDate") && vm.StartDate < today)
        {
            ModelState.AddModelError("StartDate", "Start Date out of range.");
        }

        if (ModelState.IsValid("StartDate") && ModelState.IsValid("EndDate") && vm.EndDate < vm.StartDate)
        {
            ModelState.AddModelError("EndDate", "End Date must not be before Start Date.");
        }

        // Count both dates, so the same date twice is 1 day
        if (ModelState.IsValid("StartDate") && ModelState.IsValid("EndDate") &&
            vm.EndDate.DayNumber - vm.StartDate.DayNumber + 1 > 31)
        {
            ModelState.AddModelError("EndDate", "Date range must not exceed 31 days.");
        }

        if (ModelState.IsValid("StartTime") &&
            (vm.StartTime.Minute != 0 || vm.StartTime.Second != 0 ||
             vm.StartTime.Hour < 8 || vm.StartTime.Hour > 19))
        {
            ModelState.AddModelError("StartTime", "Start Time must be on the hour from 08:00 to 19:00.");
        }

        if (ModelState.IsValid("EndTime") &&
            (vm.EndTime.Minute != 0 || vm.EndTime.Second != 0 ||
             vm.EndTime.Hour < 9 || vm.EndTime.Hour > 20))
        {
            ModelState.AddModelError("EndTime", "End Time must be on the hour from 09:00 to 20:00.");
        }

        if (ModelState.IsValid("StartTime") && ModelState.IsValid("EndTime") && vm.EndTime <= vm.StartTime)
        {
            ModelState.AddModelError("EndTime", "End Time must be after Start Time.");
        }

        if (ModelState.IsValid("CategoryId") && vm.CategoryId != null &&
            !db.Categories.Any(c => c.Id == vm.CategoryId))
        {
            ModelState.AddModelError("CategoryId", "Invalid Category.");
        }

        if (ModelState.IsValid("FacilityId") && vm.FacilityId != null)
        {
            var facility = db.Facilities.Find(vm.FacilityId);

            if (facility == null)
            {
                ModelState.AddModelError("FacilityId", "Invalid Facility.");
            }
            else if (ModelState.IsValid("CategoryId") && vm.CategoryId != null && facility.CategoryId != vm.CategoryId)
            {
                ModelState.AddModelError("FacilityId", "Facility is not in the selected category.");
            }
        }

        if (ModelState.IsValid("PeakFrom") && ModelState.IsValid("PeakTo"))
        {
            if (vm.PeakFrom.HasValue != vm.PeakTo.HasValue)
            {
                ModelState.AddModelError("", "Enter both Peak From and Peak To, or leave both empty.");
            }
            else if (vm.PeakFrom.HasValue && vm.PeakTo.HasValue)
            {
                var from = vm.PeakFrom.Value;
                var to = vm.PeakTo.Value;

                if (from.Minute != 0 || from.Second != 0 || from.Hour < 8 || from.Hour > 19)
                {
                    ModelState.AddModelError("PeakFrom", "Peak From must be on the hour from 08:00 to 19:00.");
                }

                if (to.Minute != 0 || to.Second != 0 || to.Hour < 9 || to.Hour > 20)
                {
                    ModelState.AddModelError("PeakTo", "Peak To must be on the hour from 09:00 to 20:00.");
                }

                if (ModelState.IsValid("PeakFrom") && ModelState.IsValid("PeakTo") && to <= from)
                {
                    ModelState.AddModelError("PeakTo", "Peak To must be after Peak From.");
                }
            }
        }

        if (!ModelState.IsValid)
        {
            ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name");
            ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name");
            return View(vm);
        }

        // One facility, else one category's facilities, else all
        var facilities = db.Facilities.AsQueryable();

        if (vm.FacilityId != null)
        {
            facilities = facilities.Where(f => f.Id == vm.FacilityId);
        }
        else if (vm.CategoryId != null)
        {
            facilities = facilities.Where(f => f.CategoryId == vm.CategoryId);
        }

        var facilityIds = facilities.Select(f => f.Id).ToList();

        // Load the existing slots in the range once, then check them in memory
        var existing = db.TimeSlots
                         .Where(s => s.Date >= vm.StartDate && s.Date <= vm.EndDate)
                         .Select(s => new { s.FacilityId, s.Date, s.StartTime })
                         .ToList();

        int created = 0;
        int skipped = 0;
        int days = vm.EndDate.DayNumber - vm.StartDate.DayNumber + 1;

        foreach (var facilityId in facilityIds)
        {
            // Count days instead of stepping past EndDate, so 9999-12-31 does not overflow
            for (int d = 0; d < days; d++)
            {
                var date = vm.StartDate.AddDays(d);

                for (int hour = vm.StartTime.Hour; hour < vm.EndTime.Hour; hour++)
                {
                    var start = new TimeOnly(hour, 0);

                    bool passed = date == today && start <= now;
                    bool exists = existing.Any(s => s.FacilityId == facilityId && s.Date == date && s.StartTime == start);

                    if (passed || exists)
                    {
                        skipped++;
                        continue;
                    }

                    db.TimeSlots.Add(new()
                    {
                        FacilityId = facilityId,
                        Date = date,
                        StartTime = start,
                        EndTime = start.AddHours(1),
                        IsPeak = vm.PeakFrom.HasValue && vm.PeakTo.HasValue &&
                                 vm.PeakFrom.Value <= start && start < vm.PeakTo.Value,
                    });
                    created++;
                }
            }
        }

        db.SaveChanges();

        TempData["Info"] = $"{created} created, {skipped} skipped.";
        return RedirectToAction("Index", new { date = vm.StartDate.ToString("yyyy-MM-dd") });
    }

    // GET: TimeSlot/Block
    public IActionResult Block()
    {
        var vm = new BlockSlotVM
        {
            StartDate = DateTime.Today.AddDays(7).ToDateOnly(),
            EndDate = DateTime.Today.AddDays(13).ToDateOnly(),
        };

        ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name");
        ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name");
        return View(vm);
    }

    // POST: TimeSlot/Block
    [HttpPost]
    public IActionResult Block(BlockSlotVM vm)
    {
        var today = DateTime.Today.ToDateOnly();
        bool block = vm.Action == "Block";

        // Block: 7 or more days ahead (users cannot see those days yet). Unblock: today onward.
        if (ModelState.IsValid("Action") && ModelState.IsValid("StartDate"))
        {
            if (block && vm.StartDate < today.AddDays(7))
            {
                ModelState.AddModelError("StartDate", "Start Date must be at least 7 days from today to block.");
            }
            else if (!block && vm.StartDate < today)
            {
                ModelState.AddModelError("StartDate", "Start Date out of range.");
            }
        }

        if (ModelState.IsValid("StartDate") && ModelState.IsValid("EndDate") && vm.EndDate < vm.StartDate)
        {
            ModelState.AddModelError("EndDate", "End Date must not be before Start Date.");
        }

        // Count both dates, so the same date twice is 1 day
        if (ModelState.IsValid("StartDate") && ModelState.IsValid("EndDate") &&
            vm.EndDate.DayNumber - vm.StartDate.DayNumber + 1 > 31)
        {
            ModelState.AddModelError("EndDate", "Date range must not exceed 31 days.");
        }

        if (ModelState.IsValid("StartTime") &&
            (vm.StartTime.Minute != 0 || vm.StartTime.Second != 0 ||
             vm.StartTime.Hour < 8 || vm.StartTime.Hour > 19))
        {
            ModelState.AddModelError("StartTime", "Start Time must be on the hour from 08:00 to 19:00.");
        }

        if (ModelState.IsValid("EndTime") &&
            (vm.EndTime.Minute != 0 || vm.EndTime.Second != 0 ||
             vm.EndTime.Hour < 9 || vm.EndTime.Hour > 20))
        {
            ModelState.AddModelError("EndTime", "End Time must be on the hour from 09:00 to 20:00.");
        }

        if (ModelState.IsValid("StartTime") && ModelState.IsValid("EndTime") && vm.EndTime <= vm.StartTime)
        {
            ModelState.AddModelError("EndTime", "End Time must be after Start Time.");
        }

        if (ModelState.IsValid("CategoryId") && vm.CategoryId != null &&
            !db.Categories.Any(c => c.Id == vm.CategoryId))
        {
            ModelState.AddModelError("CategoryId", "Invalid Category.");
        }

        if (ModelState.IsValid("FacilityId") && vm.FacilityId != null)
        {
            var facility = db.Facilities.Find(vm.FacilityId);

            if (facility == null)
            {
                ModelState.AddModelError("FacilityId", "Invalid Facility.");
            }
            else if (ModelState.IsValid("CategoryId") && vm.CategoryId != null && facility.CategoryId != vm.CategoryId)
            {
                ModelState.AddModelError("FacilityId", "Facility is not in the selected category.");
            }
        }

        if (!ModelState.IsValid)
        {
            ViewBag.CategoryList = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name");
            ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name");
            return View(vm);
        }

        // Slots in the date and time range: one facility, else one category's facilities, else all
        var slots = db.TimeSlots
                      .Include(s => s.BookingSlots)
                      .ThenInclude(bs => bs.Booking)
                      .Where(s => s.Date >= vm.StartDate && s.Date <= vm.EndDate)
                      .Where(s => s.StartTime >= vm.StartTime && s.StartTime < vm.EndTime);

        if (vm.FacilityId != null)
        {
            slots = slots.Where(s => s.FacilityId == vm.FacilityId);
        }
        else if (vm.CategoryId != null)
        {
            slots = slots.Where(s => s.Facility.CategoryId == vm.CategoryId);
        }

        var now = DateTime.Now;
        int done = 0;
        int skipped = 0;

        foreach (var s in slots.ToList())
        {
            // Active booking = Confirmed, or Pending still within the 15-minute hold
            bool hasActive = s.BookingSlots.Any(bs => bs.Booking.Status == "Confirmed" ||
                                                      (bs.Booking.Status == "Pending" && bs.Booking.HoldExpiresAt > now));

            // Block skips slots already blocked or booked. Unblock skips slots not blocked.
            if ((block && (s.IsBlocked || hasActive)) || (!block && !s.IsBlocked))
            {
                skipped++;
                continue;
            }

            s.IsBlocked = block;
            done++;
        }

        db.SaveChanges();

        TempData["Info"] = block ? $"{done} blocked, {skipped} skipped." : $"{done} unblocked, {skipped} skipped.";
        return RedirectToAction("Index", new { date = vm.StartDate.ToString("yyyy-MM-dd") });
    }

    // POST: TimeSlot/BlockSlot
    [HttpPost]
    public IActionResult BlockSlot(int id)
    {
        var s = db.TimeSlots.Find(id);

        if (s == null)
        {
            TempData["Info"] = "Time slot not found.";
            return RedirectToAction("Index");
        }

        var now = DateTime.Now;
        bool hasActive = db.BookingSlots.Any(bs => bs.TimeSlotId == s.Id &&
                                                   (bs.Booking.Status == "Confirmed" ||
                                                    (bs.Booking.Status == "Pending" && bs.Booking.HoldExpiresAt > now)));

        if (s.IsBlocked)
        {
            TempData["Info"] = "Time slot is already blocked.";
        }
        else if (s.Date < DateTime.Today.AddDays(7).ToDateOnly())
        {
            TempData["Info"] = "Only time slots 7 or more days from today can be blocked.";
        }
        else if (hasActive)
        {
            TempData["Info"] = "Cannot block a time slot that has active bookings.";
        }
        else
        {
            s.IsBlocked = true;
            db.SaveChanges();

            TempData["Info"] = "Time slot blocked.";
        }

        return RedirectToAction("Index", new { facilityId = s.FacilityId, date = s.Date.ToString("yyyy-MM-dd") });
    }

    // POST: TimeSlot/UnblockSlot
    [HttpPost]
    public IActionResult UnblockSlot(int id)
    {
        var s = db.TimeSlots.Find(id);

        if (s == null)
        {
            TempData["Info"] = "Time slot not found.";
            return RedirectToAction("Index");
        }

        if (!s.IsBlocked)
        {
            TempData["Info"] = "Time slot is not blocked.";
        }
        else
        {
            s.IsBlocked = false;
            db.SaveChanges();

            TempData["Info"] = "Time slot unblocked.";
        }

        return RedirectToAction("Index", new { facilityId = s.FacilityId, date = s.Date.ToString("yyyy-MM-dd") });
    }

    // GET: TimeSlot/Update
    public IActionResult Update(int? id)
    {
        var s = db.TimeSlots.Find(id);

        if (s == null)
        {
            return RedirectToAction("Index");
        }

        if (s.IsBlocked)
        {
            TempData["Info"] = "Unblock this slot before editing it.";
            return RedirectToAction("Index");
        }

        if (db.BookingSlots.Any(bs => bs.TimeSlotId == s.Id))
        {
            TempData["Info"] = "Cannot update a time slot that has bookings.";
            return RedirectToAction("Index");
        }

        var vm = new TimeSlotVM
        {
            Id = s.Id,
            FacilityId = s.FacilityId,
            Date = s.Date,
            StartTime = s.StartTime,
            IsPeak = s.IsPeak,
        };

        ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name");
        return View(vm);
    }

    // POST: TimeSlot/Update
    [HttpPost]
    public IActionResult Update(TimeSlotVM vm)
    {
        var s = db.TimeSlots.Find(vm.Id);

        if (s == null)
        {
            return RedirectToAction("Index");
        }

        if (s.IsBlocked)
        {
            TempData["Info"] = "Unblock this slot before editing it.";
            return RedirectToAction("Index");
        }

        if (db.BookingSlots.Any(bs => bs.TimeSlotId == s.Id))
        {
            TempData["Info"] = "Cannot update a time slot that has bookings.";
            return RedirectToAction("Index");
        }

        var today = DateTime.Today.ToDateOnly();
        var now = DateTime.Now.ToTimeOnly();

        if (ModelState.IsValid("FacilityId") && !db.Facilities.Any(f => f.Id == vm.FacilityId))
        {
            ModelState.AddModelError("FacilityId", "Invalid Facility.");
        }

        if (ModelState.IsValid("Date") && vm.Date < today)
        {
            ModelState.AddModelError("Date", "Date out of range.");
        }

        if (ModelState.IsValid("StartTime") &&
            (vm.StartTime.Minute != 0 || vm.StartTime.Second != 0 ||
             vm.StartTime.Hour < 8 || vm.StartTime.Hour > 19))
        {
            ModelState.AddModelError("StartTime", "Start Time must be on the hour from 08:00 to 19:00.");
        }

        if (ModelState.IsValid("Date") && ModelState.IsValid("StartTime") &&
            vm.Date == today && vm.StartTime <= now)
        {
            ModelState.AddModelError("StartTime", "Start Time has already passed.");
        }

        // Ignore the slot itself when checking for duplicates
        if (ModelState.IsValid &&
            db.TimeSlots.Any(t => t.FacilityId == vm.FacilityId && t.Date == vm.Date && t.StartTime == vm.StartTime && t.Id != vm.Id))
        {
            ModelState.AddModelError("StartTime", "This time slot already exists.");
        }

        if (ModelState.IsValid)
        {
            s.FacilityId = vm.FacilityId;
            s.Date = vm.Date;
            s.StartTime = vm.StartTime;
            s.EndTime = vm.StartTime.AddHours(1);
            s.IsPeak = vm.IsPeak;
            db.SaveChanges();

            TempData["Info"] = "Time slot updated.";
            return RedirectToAction("Index", new { facilityId = s.FacilityId, date = s.Date.ToString("yyyy-MM-dd") });
        }

        ViewBag.FacilityList = new SelectList(db.Facilities.OrderBy(f => f.Name), "Id", "Name");
        return View(vm);
    }

    // POST: TimeSlot/Delete
    [HttpPost]
    public IActionResult Delete(int? id)
    {
        var s = db.TimeSlots.Find(id);

        if (s == null)
        {
            return RedirectToAction("Index");
        }

        if (db.BookingSlots.Any(bs => bs.TimeSlotId == s.Id))
        {
            TempData["Info"] = "Cannot delete a time slot that has bookings.";
        }
        else
        {
            db.TimeSlots.Remove(s);
            db.SaveChanges();

            TempData["Info"] = "Time slot deleted.";
        }

        // Go back to the referring page only if it is on this site, otherwise to Index
        var referer = Request.Headers.Referer.ToString();
        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) &&
            uri.Authority == Request.Host.Value &&
            Url.IsLocalUrl(uri.PathAndQuery))
        {
            return Redirect(uri.PathAndQuery);
        }

        return RedirectToAction("Index", new { facilityId = s.FacilityId, date = s.Date.ToString("yyyy-MM-dd") });
    }
}
