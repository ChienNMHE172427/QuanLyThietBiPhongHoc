using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using PRN_Project.Hubs;
using PRN_Project.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();

// Đăng ký AppDbContext với chuỗi kết nối từ appsettings.json
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Cấu hình xác thực bằng Cookie (Cookie Authentication) cho toàn bộ hệ thống
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";               // Chưa đăng nhập -> tự đẩy về trang Login
        options.LogoutPath = "/Auth/Logout";             // Đường dẫn đăng xuất
        options.AccessDeniedPath = "/Auth/AccessDenied"; // Sai quyền (Role) -> đẩy về trang Từ chối truy cập
        options.Cookie.HttpOnly = true;                  // Chặn JS phía client đọc cookie (chống XSS)
        options.ExpireTimeSpan = TimeSpan.FromDays(7);   // Thời hạn cookie tối đa 7 ngày
        options.SlidingExpiration = true;                // Tự động gia hạn cookie khi người dùng còn thao tác
    });

// Cấu hình dịch vụ Email
builder.Services.AddScoped<PRN_Project.Services.IEmailService, PRN_Project.Services.SmtpEmailService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<AppDbContext>();

    if (context.Database.IsRelational())
    {
        var creator = context.GetService<IRelationalDatabaseCreator>();
        if (creator.Exists())
        {
            context.Database.ExecuteSqlRaw(@"
                IF OBJECT_ID(N'[Users]', N'U') IS NOT NULL
                BEGIN
                    IF OBJECT_ID(N'[__EFMigrationsHistory]', N'U') IS NULL
                    BEGIN
                        CREATE TABLE [__EFMigrationsHistory] (
                            [MigrationId] nvarchar(150) NOT NULL,
                            [ProductVersion] nvarchar(32) NOT NULL,
                            CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                        );
                    END

                    IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20261215122023_InitialCreate')
                    BEGIN
                        INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                        VALUES (N'20261215122023_InitialCreate', N'8.0.0');
                    END
                END
            ");
        }

        context.Database.Migrate();
    }

    DbSeeder.Seed(context);

    // Tự động khôi phục lại Email nội bộ
    var adminUser = context.Users.FirstOrDefault(u => u.UserCode == "ADMIN001");
    if (adminUser != null && adminUser.Email != "admin@cems.com")
    {
        adminUser.Email = "admin@cems.com";
    }

    // Cập nhật cho Technician
    var techUser = context.Users.FirstOrDefault(u => u.UserCode == "TECH001");
    if (techUser != null && techUser.Email != "tech@cems.com")
    {
        techUser.Email = "tech@cems.com";
    }

    // Cập nhật cho Lecturer
    var lecUser = context.Users.FirstOrDefault(u => u.UserCode == "LEC001");
    if (lecUser != null && lecUser.Email != "lecturer@cems.com")
    {
        lecUser.Email = "lecturer@cems.com";
    }

    context.SaveChanges();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();        // Định tuyến URL để xác định Controller/Action sẽ xử lý request

app.UseAuthentication(); // Xác thực: đọc Cookie để biết người dùng là ai (UserId, Role...) — phải đặt TRƯỚC Authorization
app.UseAuthorization();  // Phân quyền: kiểm tra [Authorize(Roles = "...")] trên Controller/Action

// Cấu hình route mặc định theo mô hình MVC: /{controller}/{action}/{id?}
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Đăng ký endpoint SignalR Hub cho thông báo thời gian thực (real-time)
app.MapHub<CemsHub>("/cemsHub");

app.Run();
