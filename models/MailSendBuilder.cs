using Microsoft.Graph.Models;

namespace EaglesJungscharen.Azure.Mailsender.Models;

public class MailSendBuilder
{
    private string _sendFrom;
    private string? _sendTo;
    private string? _content;
    private bool _hasQrCode;
    private string? _subject;
    private List<Attachment> _attachments = [];

    public MailSendBuilder(string sendFrom)
    {
        _sendFrom = sendFrom;
    }
    public MailSendBuilder AddSendTo(string sendTo)
    {
        _sendTo = sendTo;
        return this;
    }
    public MailSendBuilder AddContent(string content)
    {
        _content = content;
        return this;
    }
    public MailSendBuilder AddQRCode(byte[] qrCode)
    {
        _hasQrCode = true;
        _attachments.Add(new FileAttachment()
        {
            ContentType = "image/png",
            ContentBytes = qrCode,
            ContentId = "qrcode",
            Name = "Einzahlungschein.png",
            IsInline = true
        });
        return this;
    }
    public MailSendBuilder AddSubject(string subject)
    {
        _subject = subject;
        return this;
    }
    public MailSendBuilder AddAttachment(FileAttachment attachement) {
        _attachments.Add(attachement);
        return this;
    }
    public MailSendBuilder AddAttachment(string name, string contenType, byte[] content)
    {
        _attachments.Add(new FileAttachment()
        {
            ContentBytes = content,
            Name = name,
            ContentType = contenType
        });
        return this;
    }
    public MailSendBuilder ReplacePlaceHolders(string placeholder, string? value)
    {
        if (string.IsNullOrEmpty(_content))
        {
            return this;
        }
        _content = _content.Replace(placeholder, value ?? "");
        return this;
    }

    public Message BuildMailMessage()
    {
        string? content = _hasQrCode ? _content + "<img src='cid:qrcode' width='50%' height='50%'/>" : _content;
        return new Message()
        {
            Attachments = _attachments,
            Subject = _subject,
            Body = new ItemBody()
            {
                ContentType = BodyType.Html,
                Content = content
            },
            ToRecipients = [new() {
                    EmailAddress = new EmailAddress
                    {
                        Address = _sendTo?.Trim()
                    }
                }]
        };
    }
    public string GetSendFrom() {
        return _sendFrom;
    }
}