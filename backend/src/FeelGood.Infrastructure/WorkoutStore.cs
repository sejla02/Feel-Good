using System.Linq.Expressions;
using FeelGood.Application;
using FeelGood.Domain;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.Infrastructure;

public sealed class FeelGoodDb(DbContextOptions<FeelGoodDb> options) : DbContext(options)
{
    public DbSet<NutritionPlan> NutritionPlans => Set<NutritionPlan>();
    public DbSet<NutritionMeal> NutritionMeals => Set<NutritionMeal>();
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
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<WorkoutLog> WorkoutLogs => Set<WorkoutLog>();
    public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<RefundRequest> RefundRequests => Set<RefundRequest>();
    public DbSet<StripeEvent> StripeEvents => Set<StripeEvent>();
    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<WorkoutType> WorkoutTypes => Set<WorkoutType>();
    public DbSet<DietType> DietTypes => Set<DietType>();
    public DbSet<FitnessGoal> FitnessGoals => Set<FitnessGoal>();
    public DbSet<TrainerSpecialty> TrainerSpecialties => Set<TrainerSpecialty>();
    public DbSet<ContentImage> ContentImages => Set<ContentImage>();
    public DbSet<PlatformSettings> PlatformSettings => Set<PlatformSettings>();

    /// <summary>The ratings that count towards averages.</summary>
    public IQueryable<ContentRating> VisibleRatings => ContentRatings.Where(x => x.HiddenAt == null);

    private static void Reference<T>(ModelBuilder model, params T[] items) where T : ReferenceItem => model.Entity<T>(item =>
    {
        // Added entries continue after the ids used below.
        item.Property(x => x.Id).HasIdentityOptions(startValue: 101);
        item.Property(x => x.Name).HasMaxLength(80);
        item.HasIndex(x => x.Name).IsUnique();
        item.HasData(items);
    });

    protected override void OnModelCreating(ModelBuilder model)
    {
        Reference<WorkoutType>(model, new() { Id = 1, Name = "Snaga", BmiEffect = BmiEffect.GainWeight },
            new() { Id = 2, Name = "Kardio", BmiEffect = BmiEffect.LoseWeight }, new() { Id = 3, Name = "HIIT" },
            new() { Id = 4, Name = "Mobilnost", BmiEffect = BmiEffect.LoseWeight }, new() { Id = 5, Name = "Joga" },
            new() { Id = WorkoutType.Other, Name = "Ostalo" });
        Reference<DietType>(model, new() { Id = 1, Name = "Uravnotežena" }, new() { Id = 2, Name = "Mediteranska" },
            new() { Id = 3, Name = "Vegetarijanska" }, new() { Id = 4, Name = "Veganska" }, new() { Id = 5, Name = "Keto" },
            new() { Id = 6, Name = "Visokoproteinska" }, new() { Id = DietType.Other, Name = "Ostalo" });
        Reference<FitnessGoal>(model, new() { Id = 1, Name = "Smanjiti težinu", BmiEffect = BmiEffect.LoseWeight },
            new() { Id = 2, Name = "Povećati mišićnu masu", BmiEffect = BmiEffect.GainWeight },
            new() { Id = 3, Name = "Održati kondiciju" }, new() { Id = 4, Name = "Unaprijediti zdravlje" });
        Reference<TrainerSpecialty>(model, new() { Id = 1, Name = "Fitness" }, new() { Id = 2, Name = "Ishrana" }, new() { Id = 3, Name = "Medicina" });
        model.Entity<ContentImage>(image =>
        {
            image.HasOne<Workout>().WithOne().HasForeignKey<ContentImage>(x => x.WorkoutId).OnDelete(DeleteBehavior.Cascade);
            image.HasOne<NutritionPlan>().WithOne().HasForeignKey<ContentImage>(x => x.NutritionPlanId).OnDelete(DeleteBehavior.Cascade);
            image.Property(x => x.ContentType).HasMaxLength(40);
            image.ToTable(t => t.HasCheckConstraint("CK_ContentImage_Content", "(\"WorkoutId\" IS NULL) <> (\"NutritionPlanId\" IS NULL)"));
        });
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
            notice.HasOne<Workout>().WithMany().HasForeignKey(x => x.WorkoutId).OnDelete(DeleteBehavior.SetNull);
            notice.HasOne<NutritionPlan>().WithMany().HasForeignKey(x => x.NutritionPlanId).OnDelete(DeleteBehavior.SetNull);
            notice.HasIndex(x => new { x.OwnerId, x.At });
            notice.ToTable(t => t.HasCheckConstraint("CK_MemberNotice_Kind", "\"Kind\" BETWEEN 1 AND 3"));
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
            account.HasOne(x => x.Goal).WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.Restrict);
            account.HasOne(x => x.Specialty).WithMany().HasForeignKey(x => x.SpecialtyId).OnDelete(DeleteBehavior.Restrict);
            account.HasIndex(x => x.Username).IsUnique();
            account.HasIndex(x => x.Email).IsUnique();
            account.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Account_Sex", "\"Sex\" BETWEEN 1 AND 2");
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
            workout.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            workout.HasOne(x => x.Type).WithMany().HasForeignKey(x => x.TypeId).OnDelete(DeleteBehavior.Restrict);
            workout.HasOne(x => x.Goal).WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.Restrict);
            workout.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Workout_Duration", "\"DurationMinutes\" BETWEEN 1 AND 1440");
                t.HasCheckConstraint("CK_Workout_Difficulty", "\"Difficulty\" BETWEEN 1 AND 3");
                t.HasCheckConstraint("CK_Workout_Calories", "\"Calories\" BETWEEN 1 AND 5000");
            });
        });
        model.Entity<NutritionPlan>(plan =>
        {
            plan.Property(x => x.Name).HasMaxLength(120).IsRequired();
            plan.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            plan.Property(x => x.MealSchedule).HasMaxLength(4000).IsRequired();
            plan.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            plan.HasOne(x => x.DietType).WithMany().HasForeignKey(x => x.DietTypeId).OnDelete(DeleteBehavior.Restrict);
            plan.HasOne(x => x.Goal).WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.Restrict);
            plan.HasMany(x => x.Meals).WithOne().HasForeignKey(x => x.NutritionPlanId).OnDelete(DeleteBehavior.Cascade);
            plan.ToTable(t =>
            {
                t.HasCheckConstraint("CK_NutritionPlan_Duration", "\"DurationDays\" BETWEEN 1 AND 365");
                t.HasCheckConstraint("CK_NutritionPlan_Calories", "\"DailyCalories\" BETWEEN 1 AND 10000");
            });
        });
        model.Entity<Enrollment>(enrollment =>
        {
            enrollment.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            enrollment.HasOne(x => x.Workout).WithMany().HasForeignKey(x => x.WorkoutId).OnDelete(DeleteBehavior.Restrict);
            enrollment.HasOne(x => x.NutritionPlan).WithMany().HasForeignKey(x => x.NutritionPlanId).OnDelete(DeleteBehavior.Restrict);
            enrollment.HasIndex(x => new { x.AccountId, x.WorkoutId }).IsUnique().HasFilter("\"Status\" = 1");
            enrollment.HasIndex(x => new { x.AccountId, x.NutritionPlanId }).IsUnique().HasFilter("\"Status\" = 1");
            enrollment.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Enrollment_Content", "(\"WorkoutId\" IS NULL) <> (\"NutritionPlanId\" IS NULL)");
                t.HasCheckConstraint("CK_Enrollment_Status",
                    "\"Status\" BETWEEN 1 AND 3 AND (\"Status\" = 1) = (\"EndedAt\" IS NULL)");
            });
        });
        model.Entity<WorkoutLog>(log =>
        {
            log.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            log.HasOne<Workout>().WithMany().HasForeignKey(x => x.WorkoutId).OnDelete(DeleteBehavior.Restrict);
            log.HasOne(x => x.Type).WithMany().HasForeignKey(x => x.TypeId).OnDelete(DeleteBehavior.Restrict);
            log.Property(x => x.Name).HasMaxLength(120);
            log.HasIndex(x => new { x.AccountId, x.Day });
            log.ToTable(t =>
            {
                t.HasCheckConstraint("CK_WorkoutLog_Duration", "\"DurationMinutes\" BETWEEN 1 AND 1440");
                t.HasCheckConstraint("CK_WorkoutLog_Calories", "\"Calories\" BETWEEN 1 AND 5000");
            });
        });
        model.Entity<MembershipPlan>(plan =>
        {
            plan.Property(x => x.Name).HasMaxLength(120);
            plan.Property(x => x.Description).HasMaxLength(1000);
            plan.Property(x => x.Price).HasPrecision(10, 2);
            plan.ToTable(t =>
            {
                t.HasCheckConstraint("CK_MembershipPlan_Price", "\"Price\" BETWEEN 1 AND 10000");
                t.HasCheckConstraint("CK_MembershipPlan_Duration", "\"DurationDays\" BETWEEN 1 AND 365");
            });
        });
        model.Entity<Payment>(payment =>
        {
            payment.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            payment.HasOne<MembershipPlan>().WithMany().HasForeignKey(x => x.MembershipPlanId).OnDelete(DeleteBehavior.Restrict);
            payment.Property(x => x.PlanName).HasMaxLength(120);
            payment.Property(x => x.Amount).HasPrecision(10, 2);
            payment.Property(x => x.Currency).HasMaxLength(3);
            payment.Property(x => x.StripeSessionId).HasMaxLength(255);
            payment.Property(x => x.StripePaymentIntentId).HasMaxLength(255);
            payment.HasIndex(x => x.StripeSessionId).IsUnique();
            payment.HasIndex(x => x.StripePaymentIntentId).IsUnique();
            payment.ToTable(t => t.HasCheckConstraint("CK_Payment_Status",
                "\"Status\" BETWEEN 1 AND 4 AND (\"Status\" IN (2,4)) = (\"PaidAt\" IS NOT NULL)"));
        });
        model.Entity<Membership>(membership =>
        {
            membership.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            membership.HasOne<Payment>().WithOne().HasForeignKey<Membership>(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            membership.HasIndex(x => new { x.AccountId, x.EndsAt });
            membership.ToTable(t => t.HasCheckConstraint("CK_Membership_Period", "\"EndsAt\" > \"StartsAt\""));
        });
        model.Entity<RefundRequest>(refund =>
        {
            refund.HasOne<Payment>().WithMany(x => x.Refunds).HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            refund.HasOne<Account>().WithMany().HasForeignKey(x => x.ResolvedById).OnDelete(DeleteBehavior.Restrict);
            refund.Property(x => x.Reason).HasMaxLength(500);
            refund.Property(x => x.AdminNote).HasMaxLength(500);
            refund.Property(x => x.StripeRefundId).HasMaxLength(255);
            refund.HasIndex(x => x.PaymentId).IsUnique().HasFilter("\"Status\" IN (1,2)");
            refund.ToTable(t => t.HasCheckConstraint("CK_RefundRequest_Status", "\"Status\" BETWEEN 1 AND 3"));
        });
        model.Entity<PasswordReset>(reset =>
        {
            reset.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            reset.Property(x => x.CodeHash).HasMaxLength(255);
        });
        model.Entity<OutboxMessage>(message =>
        {
            message.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            message.HasOne(x => x.PasswordReset).WithMany().HasForeignKey(x => x.PasswordResetId).OnDelete(DeleteBehavior.Restrict);
            message.HasIndex(x => x.Id).HasDatabaseName("IX_OutboxMessages_Waiting").HasFilter("\"PublishedAt\" IS NULL");
            message.ToTable(t => t.HasCheckConstraint("CK_OutboxMessage_Kind",
                "\"Kind\" BETWEEN 1 AND 2 AND (\"Kind\" = 1) = (\"PasswordResetId\" IS NOT NULL)"));
        });
        model.Entity<PlatformSettings>(settings =>
        {
            settings.Property(x => x.Id).ValueGeneratedNever();
            foreach (var weight in settings.Metadata.GetProperties().Where(x => x.ClrType == typeof(decimal)))
            {
                weight.SetPrecision(3);
                weight.SetScale(1);
            }
            settings.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PlatformSettings_Single", "\"Id\" = 1");
                t.HasCheckConstraint("CK_PlatformSettings_Count", "\"RecommendationsPerKind\" BETWEEN 1 AND 10");
                t.HasCheckConstraint("CK_PlatformSettings_Weights", string.Join(" AND ", new[] { "Interest", "Goal", "Activity", "Rating",
                    "Bmi", "Level", "Popularity" }.Select(name => $"\"{name}Weight\" BETWEEN 0 AND 5")));
            });
        });
        model.Entity<StripeEvent>(received =>
        {
            received.Property(x => x.Id).HasMaxLength(255);
            received.Property(x => x.Type).HasMaxLength(120);
        });
        model.Entity<NutritionMeal>(meal =>
        {
            meal.Property(x => x.Name).HasMaxLength(120).IsRequired();
            meal.Property(x => x.ProteinG).HasPrecision(5, 2);
            meal.Property(x => x.CarbsG).HasPrecision(5, 2);
            meal.Property(x => x.FatG).HasPrecision(5, 2);
            meal.ToTable(t =>
            {
                t.HasCheckConstraint("CK_NutritionMeal_Calories", "\"Calories\" BETWEEN 0 AND 5000");
                t.HasCheckConstraint("CK_NutritionMeal_Macros",
                    "\"ProteinG\" BETWEEN 0 AND 500 AND \"CarbsG\" BETWEEN 0 AND 500 AND \"FatG\" BETWEEN 0 AND 500");
            });
        });
    }
}

public sealed class WorkoutStore(FeelGoodDb db) : IWorkouts
{
    private Expression<Func<Workout, WorkoutDto>> Project =>
        x => new(x.Id, x.Name, x.Description, x.DurationMinutes, x.TypeId, x.Type.Name, x.Difficulty,
            x.GoalId, x.Goal!.Name, x.Calories,
            x.Premium, x.Published, x.CreatedAt,
            db.Enrollments.Count(e => e.WorkoutId == x.Id && e.Status == EnrollmentStatus.Active),
            db.VisibleRatings.Where(r => r.WorkoutId == x.Id).Average(r => (double?)r.Score),
            db.ContentImages.Where(i => i.WorkoutId == x.Id).Select(i => (DateTime?)i.UpdatedAt).FirstOrDefault());

    private IQueryable<Workout> Visible(bool includeDrafts) =>
        db.Workouts.AsNoTracking().Where(x => x.DeletedAt == null && (includeDrafts || x.Published));

    private Task<Workout?> Find(int id, CancellationToken ct) =>
        db.Workouts.SingleOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, ct);

    public async Task<Page<WorkoutDto>> List(WorkoutFilter filter, int page, int size, bool includeDrafts, CancellationToken ct)
    {
        var query = Visible(includeDrafts);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(term));
        }
        if (filter.TypeId is { } type) query = query.Where(x => x.TypeId == type);
        if (filter.Difficulty is { } difficulty) query = query.Where(x => x.Difficulty == difficulty);
        if (filter.GoalId is { } goal) query = query.Where(x => x.GoalId == goal);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((page - 1) * size).Take(size).Select(Project).ToListAsync(ct);
        return new(items, total, page, size);
    }

    public Task<WorkoutDto?> Get(int id, bool includeDrafts, CancellationToken ct) =>
        Visible(includeDrafts).Where(x => x.Id == id).Select(Project).SingleOrDefaultAsync(ct);

    public async Task<WorkoutDto> Create(WorkoutInput input, CancellationToken ct)
    {
        var workout = new Workout { Name = "", Description = "", CreatedAt = DateTime.UtcNow };
        await Apply(workout, input, ct);
        db.Workouts.Add(workout);
        await Save(workout, ct);
        return (await Get(workout.Id, true, ct))!;
    }

    public async Task<bool> Update(int id, WorkoutInput input, CancellationToken ct)
    {
        var workout = await Find(id, ct);
        if (workout is null) return false;
        await Apply(workout, input, ct);
        await Save(workout, ct);
        return true;
    }

    public async Task<bool> SetPublished(int id, bool published, CancellationToken ct)
    {
        var workout = await Find(id, ct);
        if (workout is null) return false;
        workout.Published = published;
        await Save(workout, ct);
        return true;
    }

    public async Task<bool> Delete(int id, CancellationToken ct)
    {
        var workout = await Find(id, ct);
        if (workout is null) return false;
        workout.Published = false;
        workout.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private Task Save(Workout workout, CancellationToken ct)
    {
        var announce = workout.Published && workout.AnnouncedAt is null;
        if (announce) workout.AnnouncedAt = DateTime.UtcNow;
        return db.SaveAndAnnounce(announce, "Novi trening", workout.Name + (workout.Premium ? " (Premium)" : "") + " je dostupan u katalogu.",
            workout, null, ct);
    }

    private async Task Apply(Workout workout, WorkoutInput input, CancellationToken ct)
    {
        await db.RequireReference<WorkoutType>(input.TypeId, ct);
        await db.RequireReference<FitnessGoal>(input.GoalId, ct);
        workout.Name = input.Name.Trim();
        workout.Description = input.Description.Trim();
        workout.DurationMinutes = input.DurationMinutes;
        workout.TypeId = input.TypeId;
        workout.Difficulty = input.Difficulty;
        workout.GoalId = input.GoalId;
        workout.Calories = input.Calories;
        workout.Premium = input.Premium;
        workout.Published = input.Published;
    }
}
