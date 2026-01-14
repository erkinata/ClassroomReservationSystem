using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ClassApp.Data;
using ClassApp.Models;
using Microsoft.AspNetCore.Identity.UI.Services;
using ClassApp.Areas.Identity.Pages.Account;

var builder = WebApplication.CreateBuilder(args);

// 1. Razor Pages
builder.Services.AddRazorPages();

// 2. DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/"); // Login is required to access all pages.
    options.Conventions.AllowAnonymousToPage("/Account/Login");
   // options.Conventions.AllowAnonymousToPage("/Account/Register");
});


// 3. Identity Settings
//Passwords will consist of letters and numbers.
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireUppercase = false;
    options.SignIn.RequireConfirmedEmail = false;
     options.Password.RequireNonAlphanumeric = false; // can be remove later
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// 4. Cookie Settings
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";           // RazorPages default
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
});

builder.Services.AddSingleton<IEmailSender, FakeEmailSender>();
builder.Services.AddHttpClient();

var app = builder.Build();

// 5. Environment Settings
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// 6. Middleware Pipeline
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// 7. Razor Pages adding
app.MapRazorPages();


// 9. Login Redirection
app.MapGet("/", context =>
{
    context.Response.Redirect("/Identity/Account/Login");
    return Task.CompletedTask;
});

// FOR FIRST TIME LOGIN :
// username : admin@classapp.com          password: Admin123!
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        
        var context = services.GetRequiredService<ApplicationDbContext>();

        
        context.Database.Migrate();

        
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>(); 
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        
        string[] roles = { "Admin", "Instructor" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        
        string adminEmail = "admin@classapp.com";
        var adminUser = await userManager.FindByEmailAsync(adminEmail);

        if (adminUser == null)
        {
            var newAdmin = new ApplicationUser 
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                
            };

            
            var result = await userManager.CreateAsync(newAdmin, "Admin123!");

            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(newAdmin, "Admin");
            }
        }
    }
    catch (Exception ex)
    {
        
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Veritabanı oluşturulurken veya veri eklenirken bir hata oluştu.");
    }
}

app.Run();
