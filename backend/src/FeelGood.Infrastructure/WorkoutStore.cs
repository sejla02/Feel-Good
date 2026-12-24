using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed class FeelGoodDb(DbContextOptions<FeelGoodDb> options) : DbContext(options)
{
    public DbSet<NutritionPlan> NutritionPlans => Set<NutritionPlan>();
    public DbSet<RecommendationPreference> RecommendationPreferences => Set<RecommendationPreference>();
    public DbSet<ContentRating> ContentRatings => Set<ContentRating>();
    public DbSet<ConsultationMessage> ConsultationMessages => Set<ConsultationMessage>();
    public DbSet<MemberNotice> MemberNotices => Set<MemberNotice>();
    public DbSet<ConsultationSlot> ConsultationSlots => Set<ConsultationSlot>();
    public DbSet<ConsultationBooking> ConsultationBookings => Set<ConsultationBooking>();
    public DbSet<BookingChange> BookingChanges => Set<BookingChange>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<AccountPhoto> AccountPhotos => Set<AccountPhoto>();
    public DbSet<AccountSession> AccountSessions => Set<AccountSession>();
    public DbSet<ProgressEntry> ProgressEntries => Set<ProgressEntry>();
    public DbSet<Workout> Workouts => Set<Workout>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<RecommendationPreference>(preference =>
        {
            preference.HasKey(x => x.AccountId);
            preference.HasOne<Account>().WithOne().HasForeignKey<RecommendationPreference>(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            preference.Property(x => x.Interests).HasMaxLength(400);
        });
        model.Entity<ContentRating>(rating =>
        {
            rating.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            rating.HasOne<Workout>().WithMany().HasForeignKey(x => x.WorkoutId).OnDelete(DeleteBehavior.Restrict);
            rating.HasOne<NutritionPlan>().WithMany().HasForeignKey(x => x.NutritionPlanId).OnDelete(DeleteBehavior.Restrict);
            rating.HasIndex(x => new { x.AccountId, x.WorkoutId }).IsUnique();
            rating.HasIndex(x => new { x.AccountId, x.NutritionPlanId }).IsUnique();
        });
        model.Entity<ConsultationMessage>(message =>
        {
            message.Property(x => x.Body).HasMaxLength(2000);
            message.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId);
            message.HasOne<Account>().WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Restrict);
            message.HasIndex(x => new { x.BookingId, x.SentAt });
        });
        model.Entity<MemberNotice>(notice =>
        {
            notice.Property(x => x.Title).HasMaxLength(120);
            notice.Property(x => x.Body).HasMaxLength(720);
            notice.HasOne<Account>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
            notice.HasIndex(x => new { x.OwnerId, x.At });
        });
        model.Entity<ConsultationSlot>(slot =>
        {
            slot.HasOne(x => x.Trainer).WithMany().HasForeignKey(x => x.TrainerId).OnDelete(DeleteBehavior.Restrict);
            slot.HasIndex(x => new { x.TrainerId, x.StartsAt });
        });
        model.Entity<ConsultationBooking>(booking =>
        {
            booking.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            booking.HasOne(x => x.Slot).WithMany().HasForeignKey(x => x.SlotId).OnDelete(DeleteBehavior.Restrict);
            booking.HasMany(x => x.Changes).WithOne().HasForeignKey(x => x.ConsultationBookingId);
            booking.HasIndex(x => x.SlotId).IsUnique().HasFilter("\"Status\" IN (1,2)");
        });
        model.Entity<BookingChange>(change =>
        {
            change.Property(x => x.Reason).HasMaxLength(500);
            change.HasOne<Account>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Account>(account =>
        {
            account.Property(x => x.Id).HasMaxLength(128);
            account.Property(x => x.Username).HasMaxLength(32);
            account.Property(x => x.Email).HasMaxLength(254);
            account.Property(x => x.FirstName).HasMaxLength(80);
            account.Property(x => x.LastName).HasMaxLength(80);
            account.Property(x => x.Role).HasMaxLength(24);
            account.Property(x => x.HeightCm).HasPrecision(5, 2);
            account.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            account.HasIndex(x => x.Username).IsUnique();
            account.HasIndex(x => x.Email).IsUnique();
            account.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Account_Goal", "\"Goal\" BETWEEN 1 AND 4");
                t.HasCheckConstraint("CK_Account_Sex", "\"Sex\" BETWEEN 1 AND 2");
                t.HasCheckConstraint("CK_Account_Specialty", "\"Specialty\" BETWEEN 1 AND 3");
                t.HasCheckConstraint("CK_Account_Height", "\"HeightCm\" BETWEEN 50 AND 250");
            });
        });
        model.Entity<AccountPhoto>(photo =>
        {
            photo.HasKey(x => x.AccountId);
            photo.HasOne<Account>().WithOne().HasForeignKey<AccountPhoto>(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            photo.Property(x => x.ContentType).HasMaxLength(40);
        });
        model.Entity<AccountSession>(session =>
        {
            session.Property(x => x.Id).HasMaxLength(32);
            session.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ProgressEntry>(entry =>
        {
            entry.Property(x => x.OwnerId).HasMaxLength(128).IsRequired();
            entry.Property(x => x.Value).HasPrecision(10, 2);
            entry.Property(x => x.HeightCm).HasPrecision(5, 2);
            entry.HasIndex(x => new { x.OwnerId, x.Day });
            entry.HasOne<Account>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Workout>(workout =>
        {
            workout.Property(x => x.Name).HasMaxLength(120).IsRequired();
            workout.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            workout.ToTable(t => t.HasCheckConstraint("CK_Workout_Duration", "\"DurationMinutes\" BETWEEN 1 AND 1440"));
        });
        model.Entity<NutritionPlan>(plan =>
        {
            plan.Property(x => x.Name).HasMaxLength(120).IsRequired();
            plan.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            plan.Property(x => x.MealSchedule).HasMaxLength(4000).IsRequired();
            plan.ToTable(t =>
            {
                t.HasCheckConstraint("CK_NutritionPlan_Duration", "\"DurationDays\" BETWEEN 1 AND 365");
                t.HasCheckConstraint("CK_NutritionPlan_Calories", "\"DailyCalories\" BETWEEN 1 AND 10000");
            });
        });
    }
}

public sealed class WorkoutStore(FeelGoodDb db) : IWorkouts
{
    private static readonly Expression<Func<Workout, WorkoutDto>> Project =
        x => new(x.Id, x.Name, x.Description, x.DurationMinutes, x.Published);

    private IQueryable<Workout> Visible(bool includeDrafts) =>
        db.Workouts.AsNoTracking().Where(x => includeDrafts || x.Published);

    public async Task<Page<WorkoutDto>> List(string? search, int page, int size, bool includeDrafts, CancellationToken ct)
    {
        var query = Visible(includeDrafts);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((page - 1) * size).Take(size).Select(Project).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public Task<WorkoutDto?> Get(int id, bool includeDrafts, CancellationToken ct) =>
        Visible(includeDrafts).Where(x => x.Id == id).Select(Project).SingleOrDefaultAsync(ct);

    public async Task<WorkoutDto> Create(WorkoutInput input, CancellationToken ct)
    {
        var workout = new Workout { Name = input.Name.Trim(), Description = input.Description.Trim(),
            DurationMinutes = input.DurationMinutes, Published = input.Published };
        db.Workouts.Add(workout);
        await db.SaveChangesAsync(ct);
        return new(workout.Id, workout.Name, workout.Description, workout.DurationMinutes, workout.Published);
    }

    public async Task<bool> Update(int id, WorkoutInput input, CancellationToken ct)
    {
        var workout = await db.Workouts.FindAsync([id], ct);
        if (workout is null) return false;
        workout.Name = input.Name.Trim();
        workout.Description = input.Description.Trim();
        workout.DurationMinutes = input.DurationMinutes;
        workout.Published = input.Published;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> Archive(int id, CancellationToken ct)
    {
        var workout = await db.Workouts.FindAsync([id], ct);
        if (workout is null) return false;
        workout.Published = false;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
