using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit;
using MimeKit;
using Newtonsoft.Json;

public class Config
{
    public string imap_server { get; set; } = string.Empty;
    public string smtp_server { get; set; } = string.Empty;
    public int smtp_port { get; set; }
    public string email_user { get; set; } = string.Empty;
    public string email_pass { get; set; } = string.Empty;
    public List<string> keywords_urgent { get; set; } = new();
    public List<string> keywords_offre { get; set; } = new(); 
    public string check_folder { get; set; } = string.Empty;
    public int max_emails_to_check { get; set; } 
}
public static class ConfigLoader
{
    public static Config Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Config file not found at {path}");

        var json = File.ReadAllText(path);
        var config = JsonConvert.DeserializeObject<Config>(json);
        
        if (config == null)
            throw new InvalidDataException("Invalid config file: Json deserialization returned null.");
        return config;
    }
}


public class EmailProcessor
{
    private readonly Config _config;

    public EmailProcessor()
    {
        _config = ConfigLoader.Load("config.json");
    }

    private Config LoadConfig(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Config file not found at {path}");

        var json = File.ReadAllText(path);
        var config = JsonConvert.DeserializeObject<Config>(json);
        
        if (config == null)
            throw new InvalidDataException("Invalid config file: Json deserialization returned null.");
        
        return config;
    }

    public async Task ProcessEmailsAsync()
    {
        using var imap = new ImapClient();
        try
        {
            await imap.ConnectAsync(_config.imap_server, 993, true);
            await imap.AuthenticateAsync(_config.email_user, _config.email_pass);

            var inbox = imap.GetFolder(_config.check_folder);
            await inbox.OpenAsync(FolderAccess.ReadWrite);

            var uids = await inbox.SearchAsync(MailKit.Search.SearchQuery.All);
            var toCheck = uids.TakeLast(_config.max_emails_to_check);

            foreach (var uid in toCheck)
            {
                try
                {
                    var message = await inbox.GetMessageAsync(uid);

                    var fromEmail = message.From.Mailboxes.FirstOrDefault()?.Address?.ToLowerInvariant() ?? "";
                    if (fromEmail == _config.email_user.ToLowerInvariant())
                        continue;

                    string subject = message.Subject ?? "";
                    string body = message.TextBody ?? "";

                    bool matchedUrgent = _config.keywords_urgent.Any(kw => subject.Contains(kw, StringComparison.OrdinalIgnoreCase) || body.Contains(kw, StringComparison.OrdinalIgnoreCase));
                    bool matchedOffre = _config.keywords_offre.Any(kw => subject.Contains(kw, StringComparison.OrdinalIgnoreCase) || body.Contains(kw, StringComparison.OrdinalIgnoreCase));

                    if (!matchedUrgent && !matchedOffre)
                        continue;

                    var messageId = message.MessageId;
                    if (string.IsNullOrEmpty(messageId))
                        continue;

                    if (await EmailHasReplyAsync(inbox, messageId))
                        continue;

                    string labelName = matchedUrgent ? "Urgent" : "Offre";

                    await AddLabelAsync(imap, inbox, uid, labelName);

                    string snippet = (body.Length > 300 ? body[..300] : body).Replace("\r", "").Replace("\n", " ");

                    string searchUrl = $"https://mail.google.com/mail/u/0/#search/from%3A{Uri.EscapeDataString(fromEmail)}+{Uri.EscapeDataString(subject.Replace(" ", "+"))}";

                    string reminderSubject = $"Reminder: Action needed for '{labelName}'";
                    string reminderBody = $@"🚨 Mot-clé détecté

✉️ From: {message.From}
📝 Subject: {subject}

📌 Extrait:
{snippet}

🔎 Ouvrir le mail : {searchUrl}

✅ Pense-bête : Réponds directement dans Gmail.
";

                    await SendReminderEmailAsync(reminderSubject, reminderBody);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Error processing email UID {uid}: {ex.Message}");
                    // continue with next email
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error connecting or authenticating IMAP: {ex.Message}");
            throw;
        }
        finally
        {
            if (imap.IsConnected)
                await imap.DisconnectAsync(true);
        }
    }

    private async Task<bool> EmailHasReplyAsync(IMailFolder inbox, string messageId)
    {
        if (string.IsNullOrEmpty(messageId))
            return false;

        var query = MailKit.Search.SearchQuery.HeaderContains("In-Reply-To", messageId);
        var uids = await inbox.SearchAsync(query);
        return uids.Count > 0;
    }

    private async Task AddLabelAsync(ImapClient imap, IMailFolder inbox, UniqueId uid, string labelName)
    {
        try
        {
            var personalNamespace = imap.PersonalNamespaces.FirstOrDefault();
            if (personalNamespace == null)
            {
                Console.Error.WriteLine("No personal namespace found");
                return;
            }
            var rootFolder = imap.GetFolder(personalNamespace);
            var labelFolder = await rootFolder.GetSubfolderAsync(labelName);


            if (labelFolder == null)
            {
                // Crée le dossier label s'il n'existe pas
                //var root = imap.GetFolder(personalNamespace);
                //labelFolder = await root.CreateAsync(labelName, true);
                Console.Error.WriteLine($"Label folder '{labelName}' not found.");
                return;
            }

            await inbox.CopyToAsync(uid, labelFolder);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error adding label '{labelName}' to email UID {uid}: {ex.Message}");
        }
    }

    private async Task SendReminderEmailAsync(string subject, string body)
    {
        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_config.email_user, _config.email_user));
            message.To.Add(new MailboxAddress(_config.email_user, _config.email_user));
            message.Subject = subject;
            message.Body = new TextPart("plain") { Text = body };

            using var client = new SmtpClient();
            await client.ConnectAsync(_config.smtp_server, _config.smtp_port, true);
            await client.AuthenticateAsync(_config.email_user, _config.email_pass);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to send reminder: {ex.Message}");
        }
    }
}
