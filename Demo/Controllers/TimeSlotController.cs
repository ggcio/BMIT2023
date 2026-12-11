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
            EndDate = DateTime.Today.AddDays(6).ToDateOnly(),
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

    // GET: TimeSlot/Update
    public IActionResult Update(int? id)
    {
        var s = db.TimeSlots.Find(id);

        if (s == null)
        {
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
