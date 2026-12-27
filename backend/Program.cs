using Microsoft.EntityFrameworkCore;
using System.Net.Mail;

var builder = WebApplication.CreateBuilder(args);

// Use the configured connection string on Railway, or SQLite locally.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=hiretrack.db";

builder.Services.AddDbContext<RecruitmentDb>(options =>
    options.UseSqlite(connectionString));

// Set FrontendOrigin to the exact Vercel origin (no trailing slash).
var frontendOrigin = builder.Configuration["FrontendOrigin"]
    ?? "http://localhost:3000";

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(frontendOrigin.TrimEnd('/'))
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();

// Create the database on first startup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<RecruitmentDb>();
    db.Database.EnsureCreated();
}

// Homepage and health endpoint.
app.MapGet("/", () => Results.Redirect("/swagger/index.html"));

app.MapGet("/health", async (RecruitmentDb db) =>
{
    var connected = await db.Database.CanConnectAsync();

    return connected
        ? Results.Ok(new
        {
            status = "Healthy",
            application = "HireTrack API",
            version = "1.0.0",
            timestamp = DateTime.UtcNow
        })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

// List all jobs.
app.MapGet("/api/jobs", async (RecruitmentDb db) =>
    await db.Jobs.OrderByDescending(job => job.Id).ToListAsync());

// Create a new job.
app.MapPost("/api/jobs", async (JobInput input, RecruitmentDb db) =>
{
    if (string.IsNullOrWhiteSpace(input.Title) ||
        string.IsNullOrWhiteSpace(input.Company))
    {
        return Results.BadRequest("Title and company required");
    }

    var job = new Job
    {
        Title = input.Title.Trim(),
        Company = input.Company.Trim(),
        Location = string.IsNullOrWhiteSpace(input.Location)
            ? "Remote"
            : input.Location.Trim()
    };

    db.Jobs.Add(job);
    await db.SaveChangesAsync();

    return Results.Created($"/api/jobs/{job.Id}", job);
});

// Retrieve a job by ID.
app.MapGet("/api/jobs/{id:int}", async (int id, RecruitmentDb db) =>
    await db.Jobs.FindAsync(id) is Job job
        ? Results.Ok(job)
        : Results.NotFound());

// List candidate applications.
app.MapGet("/api/applications", async (RecruitmentDb db) =>
    await db.Applications.OrderByDescending(application => application.Id).ToListAsync());

// Submit a candidate application.
app.MapPost("/api/applications", async (ApplicationInput input, RecruitmentDb db) =>
{
    if (string.IsNullOrWhiteSpace(input.Name) ||
        !MailAddress.TryCreate(input.Email, out var email))
    {
        return Results.BadRequest("Valid name and email required");
    }

    if (!await db.Jobs.AnyAsync(job => job.Id == input.JobId))
    {
        return Results.NotFound("Job not found");
    }

    var normalizedEmail = email.Address.ToLowerInvariant();

    if (await db.Applications.AnyAsync(application =>
        application.JobId == input.JobId &&
        application.Email == normalizedEmail))
    {
        return Results.Conflict("Duplicate application");
    }

    var application = new CandidateApplication
    {
        Name = input.Name.Trim(),
        Email = normalizedEmail,
        JobId = input.JobId,
        Stage = "Applied"
    };

    db.Applications.Add(application);

    try
    {
        await db.SaveChangesAsync();
    }
    catch (DbUpdateException)
    {
        return Results.Conflict("Application could not be saved");
    }

    return Results.Ok(application);
});

// Update the recruitment stage.
app.MapPatch("/api/applications/{id:int}", async (
    int id, StageInput input, RecruitmentDb db) =>
{
    string[] allowedStages =
    [
        "Applied", "Screening", "Interview", "Offered", "Hired", "Rejected"
    ];

    if (!allowedStages.Contains(input.Stage))
    {
        return Results.BadRequest("Invalid stage");
    }

    var application = await db.Applications.FindAsync(id);

    if (application is null)
    {
        return Results.NotFound();
    }

    application.Stage = input.Stage;
    await db.SaveChangesAsync();

    return Results.Ok(application);
});

// Dashboard statistics.
app.MapGet("/api/stats", async (RecruitmentDb db) => new
{
    jobs = await db.Jobs.CountAsync(),
    applications = await db.Applications.CountAsync(),
    interviews = await db.Applications.CountAsync(a => a.Stage == "Interview"),
    hired = await db.Applications.CountAsync(a => a.Stage == "Hired")
});

app.Run();

record JobInput(string Title, string Company, string? Location);
record ApplicationInput(string Name, string Email, int JobId);
record StageInput(string Stage);

class Job
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Company { get; set; } = "";
    public string Location { get; set; } = "";
}

class CandidateApplication
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public int JobId { get; set; }
    public string Stage { get; set; } = "Applied";
}

class RecruitmentDb(DbContextOptions<RecruitmentDb> options) : DbContext(options)
{
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<CandidateApplication> Applications => Set<CandidateApplication>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<CandidateApplication>()
            .HasIndex(application => new { application.JobId, application.Email })
            .IsUnique();

        builder.Entity<CandidateApplication>()
            .HasOne<Job>()
            .WithMany()
            .HasForeignKey(application => application.JobId);
    }
}
