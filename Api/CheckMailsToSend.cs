
using EaglesJungscharen.Azure.Mailsender.Models;
using EaglesJungscharen.Azure.Mailsender.Services;
using GuedesPlace.ROP;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace EaglesJungscharen.Azure.Mailsender.Api;

public class CheckMailsToSend(ILogger<CheckMailsToSend> logger, SharepointClient sharepointClient, QrCodeClient qrCodeClient, MailSendClient mailSendClient)
{
    private readonly SharepointClient _sharepointClient = sharepointClient;
    private readonly QrCodeClient _qrCodeClient = qrCodeClient;
    private readonly MailSendClient _mailSendClient = mailSendClient;
    private readonly ILogger<CheckMailsToSend> _logger = logger;

    [Function("CheckMailsToSend")]
    public async Task Run([TimerTrigger("0 */1 * * * *")] TimerInfo myTimer)
    {
        _logger.LogInformation($"C# Timer trigger function executed at: {DateTime.Now}");
        Dictionary<string, MailDefinition> definitions = [];
        try
        {
            List<MailRequest> requests = await _sharepointClient.GetIncomingMails();
            foreach (MailRequest request in requests)
            {
                var result = await CreateMailSendContext(request, definitions)
                .Ensure((context) => context!.MailDefinition?.ReplyTo != null, "ReplyTo is required")
                .Ensure((context) => context!.MailDefinition?.MailText != null, "MailText is required")
                .Bind((context) => MailBuilderSetup(context!))
                .If((context) => context!.MailDefinition?.QrBill == true, async (context) => await ProcessQRCode(context!))
                .Bind((context) => AttachFiles(context!))
                .Bind((context) => ProcessPlaceHolder(context!))
                .Bind((context) => SendMail(context!));
                if (result.IsSuccess)
                {
                    await _sharepointClient.UpdateMailAsSent(request.Id);
                }
                else
                {
                    var error = FormatResultError(result);
                    _logger.LogError("Failed to process mail request with ID {RequestId}: {Error}", request.Id, error);

                    await _sharepointClient.UpdateMailAsFailed(request.Id, error);
                }
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Error in MailHandling");
        }
    }
    private static string FormatResultError(Result<MailSendContext> result)
    {
        var exception = result.Exception;
        var error = result.Error ?? "Unknown error";

        return exception == null
            ? error
            : $"{error}{Environment.NewLine}{exception.Message}{Environment.NewLine}{exception.StackTrace}";
    }

    
    private async Task<Result<MailSendContext>> CreateMailSendContext(MailRequest request, Dictionary<string, MailDefinition> definitions)
    {
        var context = new MailSendContext
        {
            MailRequest = request,
        };
        if (definitions.TryGetValue(request.MailKey, out var definition))
        {
            context.MailDefinition = definition;
            return Result<MailSendContext>.Success(context);
        }
        else
        {
            var definitionFromStore = await _sharepointClient.GetMailDefinition(request.MailKey);
            if (definitionFromStore != null)
            {
                definitions.Add(request.MailKey, definitionFromStore);
                context.MailDefinition = definitionFromStore;
                return Result<MailSendContext>.Success(context);
            }
            return Result<MailSendContext>.Failure("Mail definition not found for key " + request.MailKey);
        }
    }
    private static Result<MailSendContext> MailBuilderSetup(MailSendContext context)
    {
        var definition = context.MailDefinition!;
        var request = context.MailRequest!;
        MailSendBuilder builder = new(definition.ReplyTo!);
        builder.AddContent(definition.MailText!).AddSubject(definition.MailSubject!).AddSendTo(request.EMail);
        context.MailSendBuilder = builder;
        return Result<MailSendContext>.Success(context);
    }
    private async Task<Result<MailSendContext>> ProcessQRCode(MailSendContext context)
    {
        var definition = context.MailDefinition!;
        var request = context.MailRequest!;
        var builder = context.MailSendBuilder!;
        try
        {
            byte[] qrCode = await _qrCodeClient.GetQRCode(new InputBill()
            {
                Account = definition.IBAN!,
                Currency = request.Currency!,
                Amount = request.Amount,
                InfoText = request.InfoText,
                Creditor = new InputAddress()
                {
                    Street = definition.QrStreet,
                    HouseNumber = definition.QrHouseNumber,
                    PostalCode = definition.QrPostalCode,
                    Town = definition.QrTown,
                    Name = definition.QrName,
                    CountryCode = definition.QrCountryCode
                },
                Debitor = new InputAddress()
                {
                    Street = request.StreetAndHouseNumber,
                    PostalCode = request.PostalCode,
                    Town = request.Town,
                    Name = request.FirstName + " " + request.LastName,
                    CountryCode = request.CountryCode
                }
            });
            builder.AddQRCode(qrCode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process QR code");
            return Result<MailSendContext>.FailureWithException("Failed to process QR code", ex);
        }
        return Result<MailSendContext>.Success(context);
    }

    private static Result<MailSendContext> AttachFiles(MailSendContext context)
    {
        var definition = context.MailDefinition!;
        var builder = context.MailSendBuilder!;
        if (definition.Attachments != null)
        {
            foreach (var attachment in definition.Attachments)
            {
                builder.AddAttachment(attachment);
            }
        }
        return Result<MailSendContext>.Success(context);
    }
    private static Result<MailSendContext> ProcessPlaceHolder(MailSendContext context)
    {
        var builder = context.MailSendBuilder!;
        var request = context.MailRequest!;
        builder.ReplacePlaceHolders("{firstname}", request.FirstName);
        builder.ReplacePlaceHolders("{lastname}", request.LastName);
        builder.ReplacePlaceHolders("{additionalinfos}", request.AdditionalInfos);
        builder.ReplacePlaceHolders("{amount}", request.Amount?.ToString("N2"));
        builder.ReplacePlaceHolders("{currency}", request.Currency);
        builder.ReplacePlaceHolders("{address}", request.StreetAndHouseNumber);
        builder.ReplacePlaceHolders("{postalCode}", request.PostalCode);
        builder.ReplacePlaceHolders("{town}", request.Town);
        builder.ReplacePlaceHolders("{infotext}", request.InfoText);
        return Result<MailSendContext>.Success(context);
    }

    private async Task<Result<MailSendContext>> SendMail(MailSendContext context)
    {
        try
        {
            var builder = context.MailSendBuilder!;
            await _mailSendClient.SendMail(builder);
            return Result<MailSendContext>.Success(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send mail");
            return Result<MailSendContext>.FailureWithException("Failed to send mail", ex);
        }
    }
}

