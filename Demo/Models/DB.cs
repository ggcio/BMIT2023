using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Demo.Models;

#nullable disable warnings

public class DB(DbContextOptions options) : DbContext(options)
{
    // DB Sets
    public DbSet<User> Users { get; set; }

    public DbSet<Category> Categories { get; set; }
    public DbSet<Facility> Facilities { get; set; }
    public DbSet<FacilityPhoto> FacilityPhotos { get; set; }
    public DbSet<TimeSlot> TimeSlots { get; set; }
    public DbSet<Booking> Bookings { get; set; }
    public DbSet<BookingSlot> BookingSlots { get; set; }
    public DbSet<Payment> Payments { get; set; }
}

// Entity Classes -------------------------------------------------------------

public enum UserRole
{
    student,
    @public,
    admin,
    superAdmin
}

public class User
{
    [Key, MaxLength(100)]
    public string Email { get; set; }
    [MaxLength(100)]
    public string Password { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }

    public UserRole Role { get; set; } = UserRole.@public;

    [MaxLength(100)]
    public string? PhotoURL { get; set; }

    // Navigation Properties
    public List<Booking> Bookings { get; set; } = [];

    // Login blocking after 3 failed attempts
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }

    // Blocked by an admin (or by the SuperAdmin for admin accounts)
    public bool IsBlocked { get; set; }

    // Email verification and password reset token links
    public bool EmailVerified { get; set; }
    [MaxLength(100)]
    public string? VerifyToken { get; set; }
    public DateTime? VerifyExpiresAt { get; set; }
    [MaxLength(100)]
    public string? ResetToken { get; set; }
    public DateTime? ResetExpiresAt { get; set; }
}

// Category, Facility, FacilityPhoto, TimeSlot

public class Category
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; }

    // Navigation Properties
    public List<Facility> Facilities { get; set; } = [];
}

public class Facility
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; }

    [MaxLength(100)]
    public string Location { get; set; }

    public int Capacity { get; set; }

    [Precision(6, 2)]
    public decimal HourlyRate { get; set; }

    [Precision(6, 2)]
    public decimal PeakSurcharge { get; set; }

    // Foreign Keys
    public int CategoryId { get; set; }

    // Navigation Properties
    public Category Category { get; set; }
    public List<FacilityPhoto> Photos { get; set; } = [];
    public List<TimeSlot> TimeSlots { get; set; } = [];
}

public class FacilityPhoto
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [MaxLength(100)]
    public string FileName { get; set; }

    // Foreign Keys
    public int FacilityId { get; set; }

    // Navigation Properties
    public Facility Facility { get; set; }
}

public class TimeSlot
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public DateOnly Date { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public bool IsPeak { get; set; }

    // Blocked by an admin: closed to users
    public bool IsBlocked { get; set; }

    // Foreign Keys
    public int FacilityId { get; set; }

    // Navigation Properties
    public Facility Facility { get; set; }
    public List<BookingSlot> BookingSlots { get; set; } = [];
}

// Booking, Payment

public class Booking
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    // Price that applied when the booking was made (0 for students)
    [Precision(6, 2)]
    public decimal Price { get; set; }

    // Pending, Confirmed, Cancelled
    [MaxLength(10)]
    public string Status { get; set; }

    // A pending booking holds its capacity until this time (15 minutes)
    public DateTime? HoldExpiresAt { get; set; }

    // None, RefundDue, Refunded
    [MaxLength(10)]
    public string RefundStatus { get; set; } = "None";

    public DateTime? CheckedInAt { get; set; }

    // Foreign Keys (MemberEmail)
    [ForeignKey(nameof(User))]
    public string MemberEmail { get; set; }

    // Navigation Properties
    public User User { get; set; }
    public List<BookingSlot> BookingSlots { get; set; } = [];
    public Payment? Payment { get; set; }
}

// Bridge between a booking and the time slots it holds (one slot per booking for now)
[Index(nameof(BookingId), nameof(TimeSlotId), IsUnique = true)]
public class BookingSlot
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    // Price of this slot when the booking was made
    [Precision(6, 2)]
    public decimal Price { get; set; }

    // Foreign Keys
    public int BookingId { get; set; }
    public int TimeSlotId { get; set; }

    // Navigation Properties
    public Booking Booking { get; set; }
    public TimeSlot TimeSlot { get; set; }
}

public class Payment
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Precision(6, 2)]
    public decimal Amount { get; set; }

    // Stripe Checkout session id
    [MaxLength(200)]
    public string StripeReference { get; set; }

    // Pending, Paid, Failed
    [MaxLength(10)]
    public string Status { get; set; }

    public DateTime? PaidAt { get; set; }

    // Foreign Keys
    public int BookingId { get; set; }

    // Navigation Properties
    public Booking Booking { get; set; }
}
