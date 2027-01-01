
using Azure.Identity;
using EaglesJungscharen.Azure.Mailsender.Models;
using EaglesJungscharen.Azure.Mailsender.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Graph;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

string tenantId = builder.Configuration["tenantId"]
    ?? throw new InvalidOperationException("Missing tenantId");
string applicationId = builder.Configuration["applicationId"]
    ?? throw new InvalidOperationException("Missing applicationId");
string applicationSecret = builder.Configuration["applicationSecret"]
    ?? throw new InvalidOperationException("Missing applicationSecret");
string siteId = builder.Configuration["siteId"]
    ?? throw new InvalidOperationException("Missing siteId");
string definitionListId = builder.Configuration["definitionListId"]
    ?? throw new InvalidOperationException("Missing definitionListId");
string incomingMailListId = builder.Configuration["incomingMailListId"]
    ?? throw new InvalidOperationException("Missing incomingMailListId");
string qrCodeUrl = builder.Configuration["qrCodeUrl"]
    ?? throw new InvalidOperationException("Missing qrCodeUrl");
string qrCodeSecret = builder.Configuration["qrCodeSecret"]
    ?? throw new InvalidOperationException("Missing qrCodeSecret");

builder.Services.AddOptions<SharePointConfiguration>().Configure(o =>
{
    o.DefinitionListId = definitionListId;
    o.IncomingMailListId = incomingMailListId;
    o.SiteId = siteId;
});

builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

builder.Services.AddSingleton<GraphServiceClient>(config =>
{
    var options = new TokenCredentialOptions
    {
        AuthorityHost = AzureAuthorityHosts.AzurePublicCloud
    };
    var clientSecretCredential = new ClientSecretCredential(tenantId, applicationId, applicationSecret, options);
    return new GraphServiceClient(clientSecretCredential);
});

builder.Services.AddSingleton<SharepointClient>();
builder.Services.AddSingleton<MailSendClient>();
builder.Services.AddHttpClient<QrCodeClient>(client =>
    {
        client.BaseAddress = new Uri(qrCodeUrl!);
        client.DefaultRequestHeaders.Add("x-functions-key", qrCodeSecret);
    }).ConfigureHttpClient(config => new HttpClientHandler
    {
        UseCookies = false
    });

builder.Build().Run();
