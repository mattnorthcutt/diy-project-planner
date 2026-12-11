using System.Security.Cryptography.X509Certificates;
using DiyPlanner.Api.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Npgsql;

namespace DiyPlanner.Api;

internal static class ProductionDeployment
{
    public static bool Configure(WebApplicationBuilder builder)
    {
        if (!builder.Configuration.GetValue<bool>("ProductionDeployment:Enabled"))
        {
            return false;
        }

        var configuration = builder.Configuration;
        if (!builder.Environment.IsProduction() ||
            configuration.GetValue<bool>("ForwardedHeaders_Enabled") ||
            configuration.GetValue<bool>("ASPNETCORE_FORWARDEDHEADERS_ENABLED") ||
            configuration.GetValue<bool>("DOTNET_FORWARDEDHEADERS_ENABLED"))
        {
            throw new InvalidOperationException("Use the Production environment without automatic forwarded-header processing.");
        }

        var allowedHosts = configuration["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts.Contains('*'))
        {
            throw new InvalidOperationException("Set AllowedHosts to the explicit public hostname.");
        }

        var connection = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("DefaultConnection"));
        if (connection.SslMode != SslMode.VerifyFull)
        {
            throw new InvalidOperationException("Production PostgreSQL requires SSL Mode=VerifyFull.");
        }

        var certificate = LoadCertificate(configuration, "KeyCertificate");
        var dataProtection = builder.Services.AddDataProtection()
            .SetApplicationName("DiyProjectPlanner")
            .PersistKeysToDbContext<AppDbContext>()
            .ProtectKeysWithCertificate(certificate);

        if (configuration["ProductionDeployment:PreviousKeyCertificateBase64"] is not null ||
            configuration["ProductionDeployment:PreviousKeyCertificatePassword"] is not null)
        {
            var previousCertificate = LoadCertificate(configuration, "PreviousKeyCertificate");
            dataProtection.UnprotectKeysWithAnyCertificate(certificate, previousCertificate);
        }

        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(20));
        builder.Services.AddProblemDetails();
        return true;
    }

    public static void Use(WebApplication app)
    {
        if (app.Configuration.GetValue<bool>("ProductionDeployment:HttpsAtIngress"))
        {
            // This mode requires an HTTPS-only public ingress and an isolated HTTP backend.
            // No client-supplied forwarding header can change the scheme, host, or source IP.
            app.Use((context, next) =>
            {
                context.Request.Scheme = "https";
                return next(context);
            });
        }
        else
        {
            app.Use(async (context, next) =>
            {
                if (!context.Request.IsHttps)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }

                await next(context);
            });
        }

        app.UseExceptionHandler();
        app.UseHsts();
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'; object-src 'none'; style-src 'self' 'unsafe-inline'";
            await next(context);
        });
    }

    private static X509Certificate2 LoadCertificate(IConfiguration configuration, string prefix)
    {
        var certificate = X509CertificateLoader.LoadPkcs12(
            Convert.FromBase64String(Required(configuration, $"{prefix}Base64")),
            Required(configuration, $"{prefix}Password"),
            X509KeyStorageFlags.EphemeralKeySet);
        using var publicKey = certificate.GetRSAPublicKey();
        if (!certificate.HasPrivateKey || publicKey is null)
        {
            certificate.Dispose();
            throw new InvalidOperationException("Data Protection requires an RSA certificate with its private key.");
        }

        return certificate;
    }

    private static string Required(IConfiguration configuration, string key) =>
        configuration[$"ProductionDeployment:{key}"] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Set ProductionDeployment__{key}.");
}
