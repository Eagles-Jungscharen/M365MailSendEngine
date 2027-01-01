namespace EaglesJungscharen.Azure.Mailsender.Models;
public class MailSendContext
{
    public MailRequest? MailRequest { get; set; }
    public MailDefinition? MailDefinition { get; set; }
    public MailSendBuilder? MailSendBuilder { get; set; }
}