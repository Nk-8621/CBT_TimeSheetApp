using Meridian.Api.Auth;
using Meridian.Api.Background;
using Meridian.Api.Middleware;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Application.Services;
using Meridian.Infrastructure;
using Meridian.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---- Application + Infrastructure services ----
// (Application's own services are registered directly here — rather than
// via an AddApplication() extension inside Meridian.Application — so that
// project can stay free of any dependency-injection package reference.)

builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IMasterDataService, MasterDataService>();
//builder.Services.AddScoped<IMasterDataAdminService, MasterDataAdminService>();
builder.Services.AddScoped<ITimesheetService, TimesheetService>();
builder.Services.AddScoped<IUserStoryService, UserStoryService>();
builder.Services.AddScoped<IWeekApprovalService, WeekApprovalService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ITeamService, TeamService>();
builder.Services.AddScoped<IReportsService, ReportsService>();
builder.Services.AddScoped<IAccessControlService, AccessControlService>();
builder.Services.AddScoped<IDayTypeResolutionService, DayTypeResolutionService>();
builder.Services.AddScoped<IDayTypeRequestService, DayTypeRequestService>();
builder.Services.AddScoped<IWeekOffService, WeekOffService>(); // WEEK OFFS (Nov 2026)
builder.Services.AddScoped<IHolidayExcelService, HolidayExcelService>(); // HOLIDAY UPLOAD (Dec 2026)

builder.Services.AddScoped<ITimesheetExcelImportService, TimesheetExcelImportService>();

// ---- DAILY TIMESHEET REMINDER (Dec 2026) ----
// Emails employees who logged 0 hours on the previous working day.
// Settings: "TimesheetReminder" and "Email" sections of appsettings.json.
builder.Services.AddSingleton(builder.Configuration.GetSection("TimesheetReminder").Get<TimesheetReminderSettings>() ?? new TimesheetReminderSettings());
// Mail goes through Microsoft Graph (app-only, certificate) as the same app
// registration as sign-in ("AzureAd" TenantId / ClientId).
var emailSettings = builder.Configuration.GetSection("Email").Get<Meridian.Api.Email.EmailSettings>() ?? new Meridian.Api.Email.EmailSettings();
emailSettings.TenantId = builder.Configuration["AzureAd:TenantId"] ?? "";
emailSettings.ClientId = builder.Configuration["AzureAd:ClientId"] ?? "";
builder.Services.AddSingleton(emailSettings);
builder.Services.AddHttpClient("graph-mail");
builder.Services.AddSingleton<IEmailSender, Meridian.Api.Email.GraphEmailSender>();
builder.Services.AddScoped<ITimesheetReminderService, TimesheetReminderService>();
builder.Services.AddHostedService<TimesheetReminderHostedService>();
// NOTIFY NOT STARTED (Dec 2026): admin's "Notify" button on Team Compliance.
builder.Services.AddScoped<INotStartedNotificationService, NotStartedNotificationService>();
// NOTIFY DRAFT / LEVEL 1 APPROVERS (Dec 2026): the Draft and Pending L1 Notify buttons.
builder.Services.AddScoped<ITimesheetStatusNotificationService, TimesheetStatusNotificationService>();
// EFFECTIVE HOURS (Dec 2026): Master Data > Effective Hours (Keka file upload).
builder.Services.AddScoped<IEffectiveHoursService, EffectiveHoursService>();
// RESOURCE UTILISATION (Dec 2026): Insights > Resource Utilisation.
builder.Services.AddScoped<IResourceUtilisationService, ResourceUtilisationService>();
// LEAD BILLING-TYPE CHANGE (Dec 2026): Team Compliance > Projects.
builder.Services.AddScoped<ITeamAllocationService, TeamAllocationService>();
// LAST NOTIFIED (Dec 2026): last Notify time per week on Team Compliance.
builder.Services.AddScoped<INotifyLogService, NotifyLogService>();
// WELCOME EMAIL (Dec 2026): emailed to a new employee added in Master Data.
builder.Services.AddScoped<IWelcomeEmailService, WelcomeEmailService>();
// AUTO REMINDERS (Dec 2026): scheduled Not Started reminders and approver lists.
builder.Services.AddScoped<IAutoReminderService, AutoReminderService>();

builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

// ---- Authentication ----
// Real Microsoft Entra login — validates access tokens issued against the
// App Registration configured under "AzureAd" in appsettings.json
// (TenantId/ClientId/Audience). There is no local password login any
// more — every request must carry a Bearer token issued by Entra.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
	.AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));

builder.Services.AddAuthorization();

// ---- CORS (the React dev server runs on a different origin) ----
// Only the addresses listed under Cors:AllowedOrigins in appsettings.json may
// call this API from a browser (previously any website could).
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
	?? ["http://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
	options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
	{
		Name = "Authorization",
		Type = SecuritySchemeType.ApiKey,
		Scheme = "Bearer",
		BearerFormat = "JWT",
		In = ParameterLocation.Header,
		Description = "Paste a Bearer token issued by your Entra tenant.",
	});
	options.AddSecurityRequirement(new OpenApiSecurityRequirement
	{
		{
			new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
			Array.Empty<string>()
		},
	});
});

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();


	app.UseSwagger();
	app.UseSwaggerUI();


//app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
