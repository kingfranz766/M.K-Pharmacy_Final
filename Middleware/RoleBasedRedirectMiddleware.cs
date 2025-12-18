using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MK.Pharmacy.Middleware
{
    public class RoleBasedRedirectMiddleware
    {
        private readonly RequestDelegate _next;

        public RoleBasedRedirectMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var path = context.Request.Path.Value?.ToLower();

            // Skip middleware for login, register, and static files
            if (path == null ||
                path.StartsWith("/login") ||
                path.StartsWith("/_") ||
                path.StartsWith("/css") ||
                path.StartsWith("/js") ||
                path.StartsWith("/img") ||
                path.StartsWith("/lib"))
            {
                await _next(context);
                return;
            }

            // Check login status and role
            var isLoggedIn = context.Session.GetString("IsLoggedIn") == "true";
            var userRole = context.Session.GetString("UserRole");

            if (!isLoggedIn)
            {
                // Redirect to login if accessing protected routes
                if (IsProtectedRoute(path))
                {
                    context.Response.Redirect("/login");
                    return;
                }
            }
            else
            {
                // Role-based restrictions
                if (userRole == "Cashier")
                {
                    // Cashiers cannot access admin routes
                    if (IsAdminRoute(path))
                    {
                        context.Response.Redirect("/pos");
                        return;
                    }
                }
                else if (userRole == "Admin" || userRole == "SuperAdmin")
                {
                    // Admins can now access POS routes
                    // if (path.StartsWith("/pos"))
                    // {
                    //    context.Response.Redirect("/home");
                    //    return;
                    // }

                    // Optional: redirect admins from root "/" to dashboard
                    if (path == "/")
                    {
                        context.Response.Redirect("/home");
                        return;
                    }

                }

            }

            await _next(context);
        }

        private bool IsAdminRoute(string path)
        {
            var adminRoutes = new[]
            {
                "/home",
                "/sales",
                "/inventory",
                "/finance",
                "/reports",
                "/cashier",
                "/audit",
                "/backup"
            };

            return adminRoutes.Any(route => path.StartsWith(route));
        }

        private bool IsProtectedRoute(string path)
        {
            var protectedRoutes = new[]
            {
                "/home",
                "/sales",
                "/inventory",
                "/finance",
                "/reports",
                "/pos",
                "/cashier",
                "/profile",
                "/profile/changepassword",
                "/audit",
                "/backup"
            };

            return protectedRoutes.Any(route => path.StartsWith(route));
        }
    }
}
