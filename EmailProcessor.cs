using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MailKit.Search;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit;
using MimeKit;
using Newtonsoft.Json;

namespace RappelonApi
{
    public class EmailScore
    {
        public List<string> SuggestedLabels { get; set; } = new List<string>();
        public int UrgentScore { get; set; } = 0;
        public int OffreScore { get; set; } = 0;
        public int TransactionScore { get; set; } = 0;
        public List<string> MatchedKeywords { get; set; } = new List<string>();
    }

    public class EmailProcessor
    {
        private readonly string configPath = "config.json";
        private readonly Random random = new Random();
        
        // French-optimized regex patterns for email classification
        private readonly Dictionary<string, List<Regex>> frenchPatterns = new Dictionary<string, List<Regex>>
        {
            ["urgent"] = new List<Regex>
            {
                new Regex(@"\b(urgent|urgence|immediat|priorit[eé]|critique|important)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(asap|vite|rapidement|tout de suite)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(alarme|alerte|attention|crucial)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(d[eé]lai|echeance|expire|fin)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(rappel|relance|derniere chance)\b", RegexOptions.IgnoreCase)
            },
            ["commercial"] = new List<Regex>
            {
                new Regex(@"\b(offre|promotion|deal|solde|reduction)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(pub|publicit[eé]|marketing|commercial)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(vente|achat|prix|discount|gratuit)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(newsletter|catalogue|nouveau produit)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(economiser|epargner|cadeau|bonus)\b", RegexOptions.IgnoreCase)
            },
            ["transactions"] = new List<Regex>
            {
                new Regex(@"\b(facture|paiement|commande|achat|vente)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(transaction|transfert|virement|debit|credit)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(compte|solde|releve|extrait)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(banque|carte|paypal|cb|visa)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(euros?|eur|\$|dollar|montant|somme)\b", RegexOptions.IgnoreCase)
            }
        };

        public async Task ProcessEmailsAsync()
        {
            try
            {
                dynamic config = JsonConvert.DeserializeObject(File.ReadAllText(configPath));
                string imapServer = config.imap_server;
                string emailUser = config.email_user;
                string emailPass = config.email_pass;
                string checkFolder = config.check_folder ?? "INBOX";
                int maxEmails = config.max_emails_to_check ?? 20;

                using (var client = new ImapClient())
                {
                    await client.ConnectAsync(imapServer, 993, true);
                    await client.AuthenticateAsync(emailUser, emailPass);

                    // Ensure required labels exist
                    await EnsureLabelsExistAsync(client);

                    var inbox = client.Inbox;
                    await inbox.OpenAsync(FolderAccess.ReadWrite);

                    var searchQuery = SearchQuery.Recent.And(SearchQuery.NotSeen);
                    var uids = (await inbox.SearchAsync(searchQuery)).Take(maxEmails);

                    foreach (var uid in uids)
                    {
                        await ProcessSingleEmailAsync(client, inbox, uid);
                    }

                    await client.DisconnectAsync(true);
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error in ProcessEmailsAsync: {ex.Message}");
                throw;
            }
        }

        private async Task ProcessSingleEmailAsync(ImapClient client, IMailFolder inbox, UniqueId uid)
        {
            try
            {
                var message = await inbox.GetMessageAsync(uid);
                
                // Skip processing if this is a reminder email sent by our system
                if (IsReminderEmail(message))
                {
                    Console.WriteLine($"Skipping reminder email: {message.Subject}");
                    return;
                }

                string fromEmail = message.From.ToString();
                Console.WriteLine($"Processing email from: {fromEmail}");

                // Analyze email content with French regex patterns
                var emailScore = AnalyzeEmailContent(message);
                
                if (emailScore.SuggestedLabels.Any())
                {
                    // Apply labels to the email
                    await ApplyLabelsToEmailAsync(inbox, uid, emailScore.SuggestedLabels);
                    
                    // Create and send a reminder with analysis details
                    string snippet = GetEmailSnippet(message);
                    string searchUrl = $"https://mail.google.com/mail/u/0/#search/from%3A{Uri.EscapeDataString(fromEmail)}+{Uri.EscapeDataString(message.Subject?.Replace(" ", "+") ?? "")}";

                    // Enhanced reminder with regex analysis results
                    string reminderSubject = $"Rappel: {string.Join(", ", emailScore.SuggestedLabels)} - {message.Subject}";
                    string reminderBody = $@"Email analyse automatiquement avec Regex

Labels appliques: {string.Join(", ", emailScore.SuggestedLabels)}
Scores detectes: 
   Urgent: {emailScore.UrgentScore}
   Commercial: {emailScore.OffreScore} 
   Transactions: {emailScore.TransactionScore}

Mots-cles trouves: {string.Join(", ", emailScore.MatchedKeywords)}

Email original:
De: {message.From}
Sujet: {message.Subject}
Date: {message.Date}

Extrait:
{snippet}

Ouvrir dans Gmail: {searchUrl}

---
Analyse automatique par Rappelon API (Regex Enhanced)
";

                    await SendReminderEmailAsync(reminderSubject, reminderBody);
                }
                
                // Mark as seen
                await inbox.AddFlagsAsync(uid, MessageFlags.Seen, true);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error processing email UID {uid}: {ex.Message}");
            }
        }

        private bool IsReminderEmail(MimeMessage message)
        {
            // Check if this email was sent by our system (reminder email)
            string fromAddress = message.From.ToString().ToLower();
            string subject = message.Subject?.ToLower() ?? "";
            
            // Check for our reminder signature
            return subject.Contains("rappel:") || 
                   subject.Contains("analyse automatique") ||
                   (message.TextBody?.Contains("Rappelon API") == true);
        }

        private EmailScore AnalyzeEmailContent(MimeMessage message)
        {
            var score = new EmailScore();
            string content = GetFullEmailContent(message).ToLower();
            
            // Analyze with French regex patterns
            foreach (var category in frenchPatterns)
            {
                foreach (var pattern in category.Value)
                {
                    var matches = pattern.Matches(content);
                    if (matches.Count > 0)
                    {
                        int points = matches.Count;
                        
                        // Add matched keywords to the list
                        foreach (Match match in matches)
                        {
                            if (!score.MatchedKeywords.Contains(match.Value))
                            {
                                score.MatchedKeywords.Add(match.Value);
                            }
                        }
                        
                        // Assign points to appropriate category
                        switch (category.Key)
                        {
                            case "urgent":
                                score.UrgentScore += points;
                                break;
                            case "commercial":
                                score.OffreScore += points;
                                break;
                            case "transactions":
                                score.TransactionScore += points;
                                break;
                        }
                    }
                }
            }
            
            // Determine suggested labels based on scores (minimum threshold of 1)
            if (score.UrgentScore >= 1) score.SuggestedLabels.Add("Urgent");
            if (score.OffreScore >= 1) score.SuggestedLabels.Add("Commercial");
            if (score.TransactionScore >= 1) score.SuggestedLabels.Add("Transactions");
            
            return score;
        }

        private string GetFullEmailContent(MimeMessage message)
        {
            var content = message.Subject ?? "";
            
            if (!string.IsNullOrEmpty(message.TextBody))
            {
                content += " " + message.TextBody;
            }
            else if (!string.IsNullOrEmpty(message.HtmlBody))
            {
                // Basic HTML tag removal for analysis
                content += " " + Regex.Replace(message.HtmlBody, "<[^>]*>", " ");
            }
            
            return content;
        }

        private string GetEmailSnippet(MimeMessage message)
        {
            string body = message.TextBody ?? message.HtmlBody ?? "";
            if (string.IsNullOrEmpty(body)) return "[Aucun contenu]";
            
            // Remove HTML tags if present
            body = Regex.Replace(body, "<[^>]*>", " ");
            
            // Return first 200 characters
            return body.Length > 200 ? body.Substring(0, 200) + "..." : body;
        }

        private async Task EnsureLabelsExistAsync(ImapClient client)
        {
            // Labels need to be created manually in Gmail web interface
            // This method just logs which labels we expect to use
            string[] requiredLabels = { "Urgent", "Commercial", "Transactions" };
            
            Console.WriteLine($"Expected labels: {string.Join(", ", requiredLabels)}");
            Console.WriteLine("Note: Labels must be created manually in Gmail web interface if they don't exist");
        }

        private async Task ApplyLabelsToEmailAsync(IMailFolder inbox, UniqueId uid, List<string> labels)
        {
            try
            {
                foreach (string label in labels)
                {
                    string labelPath = $"[Gmail]/{label}";
                    
                    try
                    {
                        var labelFolder = await inbox.ParentFolder.GetSubfolderAsync(label);
                        await inbox.CopyToAsync(uid, labelFolder);
                        Console.WriteLine($"Applied label '{label}' to email");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Could not apply label '{label}': {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error applying labels: {ex.Message}");
            }
        }

        private async Task SendReminderEmailAsync(string subject, string body)
        {
            try
            {
                dynamic config = JsonConvert.DeserializeObject(File.ReadAllText(configPath));
                string smtpServer = config.smtp_server;
                int smtpPort = config.smtp_port;
                string emailUser = config.email_user;
                string emailPass = config.email_pass;

                var message = new MimeMessage();
                message.From.Add(new MailboxAddress("Rappelon API", emailUser));
                message.To.Add(new MailboxAddress("", emailUser));
                message.Subject = subject;
                message.Body = new TextPart("plain") { Text = body };

                using (var client = new SmtpClient())
                {
                    await client.ConnectAsync(smtpServer, smtpPort, true);
                    await client.AuthenticateAsync(emailUser, emailPass);
                    await client.SendAsync(message);
                    await client.DisconnectAsync(true);
                }

                Console.WriteLine("Reminder email sent successfully");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error sending reminder email: {ex.Message}");
            }
        }
    }
}