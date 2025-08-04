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
        public int FournisseurScore { get; set; } = 0;
        public int TransactionScore { get; set; } = 0;
        public List<string> MatchedKeywords { get; set; } = new List<string>();
    }

    public class EmailProcessingResult
    {
        public bool IsReminderEmail { get; set; } = false;
        public int LabelsApplied { get; set; } = 0;
        public bool ProcessedSuccessfully { get; set; } = false;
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
            ["fournisseurs"] = new List<Regex>
            {
                // Direct supplier identification
                new Regex(@"\b(fournisseur|supplier|vendor|distributeur|prestataire)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(sous-traitant|partenaire commercial|grossiste)\b", RegexOptions.IgnoreCase),
                
                // Delivery and logistics
                new Regex(@"\b(expédié|livré|livraison|en route|tracking|colissimo|dhl|ups)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(approvisionnement|stock|rupture|réapprovisionnement)\b", RegexOptions.IgnoreCase),
                
                // Supplier billing
                new Regex(@"\b(facture fournisseur|avoir|crédit fournisseur|règlement)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(échéance fournisseur|délai de paiement|conditions de paiement)\b", RegexOptions.IgnoreCase),
                
                // Product/catalog updates
                new Regex(@"\b(nouveau catalogue|mise à jour produit|tarifs fournisseur)\b", RegexOptions.IgnoreCase),
                new Regex(@"\b(disponibilité produit|référence|code article)\b", RegexOptions.IgnoreCase),
                
                // Business relationship
                new Regex(@"\b(contrat fournisseur|accord commercial|conditions générales)\b", RegexOptions.IgnoreCase)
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
                Console.WriteLine("📧 Starting email processing...");
                
                // Add debug info for config loading
                if (!File.Exists(configPath))
                {
                    throw new Exception($"Config file not found: {configPath}");
                }
                
                string configContent = File.ReadAllText(configPath);
                Console.WriteLine($"📋 Config loaded: {configContent.Substring(0, Math.Min(100, configContent.Length))}...");
                
                dynamic? config = JsonConvert.DeserializeObject(configContent);
                if (config == null)
                {
                    throw new Exception("Failed to parse config.json");
                }
                
                string imapServer = config.imap_server;
                string emailUser = config.email_user;
                string emailPass = config.email_pass;
                string checkFolder = config.check_folder ?? "INBOX";
                int maxEmails = config.max_emails_to_check ?? 50; // Increased default for all emails processing
                bool processAllEmails = config.process_all_emails ?? false; // New option to process entire inbox
                
                Console.WriteLine($"🔗 Connecting to {imapServer} with user {emailUser}");

                using (var client = new ImapClient())
                {
                    await client.ConnectAsync(imapServer, 993, true);
                    await client.AuthenticateAsync(emailUser, emailPass);
                    Console.WriteLine("✅ Connected and authenticated successfully");
                    
                    // Check if Gmail extensions are available
                    if (client.Capabilities.HasFlag(ImapCapabilities.GMailExt1))
                    {
                        Console.WriteLine("✅ Gmail extensions available");
                    }
                    else
                    {
                        Console.WriteLine("⚠️ Gmail extensions not available");
                    }

                    // Ensure required labels exist
                    await EnsureLabelsExistAsync(client);

                    var inbox = client.Inbox;
                    await inbox.OpenAsync(FolderAccess.ReadWrite);
                    Console.WriteLine($"📂 Opened inbox folder");

                    // Try multiple search strategies
                    Console.WriteLine("🔍 Searching for emails to process...");
                    
                    // Get ALL emails in the inbox (both read and unread)
                    var allUids = await inbox.SearchAsync(SearchQuery.All);
                    Console.WriteLine($"📧 Found {allUids.Count} total emails in inbox");
                    
                    if (allUids.Count == 0)
                    {
                        Console.WriteLine("❌ No emails found in inbox");
                        return;
                    }

                    // Decide how many emails to process
                    List<UniqueId> uids;
                    if (processAllEmails)
                    {
                        uids = allUids.ToList();
                        Console.WriteLine($"🎯 Processing ALL {uids.Count} emails in inbox...");
                    }
                    else
                    {
                        // Limit to maxEmails for processing (take most recent)
                        uids = allUids.TakeLast(maxEmails).ToList();
                        Console.WriteLine($"🎯 Processing {uids.Count} emails (limited to {maxEmails} most recent)...");
                    }

                    int processedCount = 0;
                    int skippedReminderCount = 0;
                    int labeledCount = 0;
                    
                    foreach (var uid in uids)
                    {
                        Console.WriteLine($"📧 Processing email {++processedCount}/{uids.Count} (UID: {uid})");
                        var result = await ProcessSingleEmailAsync(client, inbox, uid);
                        
                        if (result.IsReminderEmail)
                        {
                            skippedReminderCount++;
                        }
                        else if (result.LabelsApplied > 0)
                        {
                            labeledCount++;
                        }
                        
                        // Progress update every 10 emails when processing many
                        if (processedCount % 10 == 0 && uids.Count > 20)
                        {
                            Console.WriteLine($"📊 Progress: {processedCount}/{uids.Count} processed, {labeledCount} labeled, {skippedReminderCount} reminders skipped");
                        }
                    }

                    Console.WriteLine($"✅ Email processing completed!");
                    Console.WriteLine($"📊 Final stats: {processedCount} total processed, {labeledCount} emails labeled, {skippedReminderCount} reminder emails skipped");
                    await client.DisconnectAsync(true);
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error in ProcessEmailsAsync: {ex.Message}");
                throw;
            }
        }

        private async Task<EmailProcessingResult> ProcessSingleEmailAsync(ImapClient client, IMailFolder inbox, UniqueId uid)
        {
            var result = new EmailProcessingResult();
            
            try
            {
                var message = await inbox.GetMessageAsync(uid);
                Console.WriteLine($"📧 Email from: {message.From} | Subject: {message.Subject}");
                
                // Skip processing if this is a reminder email sent by our system
                if (IsReminderEmail(message))
                {
                    // Check if it's a manual reminder (needs special handling)
                    string fromAddress = message.From.ToString().ToLower();
                    bool isManualReminder = fromAddress.Contains("rufusion11@gmail.com") && 
                                           !message.Subject?.ToLower().Contains("analyse automatique") == true;
                    
                    if (isManualReminder)
                    {
                        Console.WriteLine($"📝 Processing manual reminder email: {message.Subject}");
                        
                        // Apply "Reminder" label and archive (remove from inbox)
                        await ApplyLabelsToEmailAsync(inbox, uid, new List<string> { "Reminder" });
                        
                        // Archive the email (remove from inbox view)
                        try
                        {
                            await inbox.AddFlagsAsync(uid, MessageFlags.Seen, true);
                            // Move to All Mail (Gmail's archive)
                            var allMailFolder = await inbox.ParentFolder.GetSubfolderAsync("[Gmail]/All Mail");
                            if (allMailFolder != null)
                            {
                                await inbox.MoveToAsync(uid, allMailFolder);
                                Console.WriteLine("📦 Manual reminder archived (hidden from inbox)");
                            }
                        }
                        catch (Exception archiveEx)
                        {
                            Console.WriteLine($"⚠️ Could not archive reminder: {archiveEx.Message}");
                        }
                        
                        result.LabelsApplied = 1;
                    }
                    else
                    {
                        Console.WriteLine($"⏭️ Skipping API reminder email: {message.Subject}");
                    }
                    
                    result.IsReminderEmail = true;
                    result.ProcessedSuccessfully = true;
                    return result;
                }

                string fromEmail = message.From.ToString();

                // Analyze email content with French regex patterns
                var emailScore = AnalyzeEmailContent(message);
                Console.WriteLine($"🧮 Analysis results - Urgent: {emailScore.UrgentScore}, Fournisseurs: {emailScore.FournisseurScore}, Transactions: {emailScore.TransactionScore}");
                Console.WriteLine($"🏷️ Keywords found: {string.Join(", ", emailScore.MatchedKeywords)}");
                Console.WriteLine($"📋 Suggested labels: {string.Join(", ", emailScore.SuggestedLabels)}");
                
                if (emailScore.SuggestedLabels.Any())
                {
                    // Apply labels to the email
                    await ApplyLabelsToEmailAsync(inbox, uid, emailScore.SuggestedLabels);
                    result.LabelsApplied = emailScore.SuggestedLabels.Count;
                    
                    // Create and send a reminder with analysis details
                    string snippet = GetEmailSnippet(message);
                    string searchUrl = $"https://mail.google.com/mail/u/0/#search/from%3A{Uri.EscapeDataString(fromEmail)}+{Uri.EscapeDataString(message.Subject?.Replace(" ", "+") ?? "")}";

                    // Enhanced reminder with regex analysis results
                    string reminderSubject = $"Rappel: {string.Join(", ", emailScore.SuggestedLabels)} - {message.Subject}";
                    string reminderBody = $@"Email analyse automatiquement avec Regex

Labels appliques: {string.Join(", ", emailScore.SuggestedLabels)}
Scores detectes: 
   Urgent: {emailScore.UrgentScore}
   Fournisseurs: {emailScore.FournisseurScore} 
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
                else
                {
                    Console.WriteLine("📋 No labels applied - email doesn't match any patterns");
                }
                
                // Mark as seen
                await inbox.AddFlagsAsync(uid, MessageFlags.Seen, true);
                Console.WriteLine("✅ Email processed successfully");
                result.ProcessedSuccessfully = true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"❌ Error processing email UID {uid}: {ex.Message}");
                result.ProcessedSuccessfully = false;
            }
            
            return result;
        }

        private bool IsReminderEmail(MimeMessage message)
        {
            string fromAddress = message.From.ToString().ToLower();
            string subject = message.Subject?.ToLower() ?? "";
            string body = message.TextBody?.ToLower() ?? message.HtmlBody?.ToLower() ?? "";
            
            // Check for API-generated reminder emails
            bool isApiReminder = subject.Contains("rappel:") || 
                                subject.Contains("analyse automatique") ||
                                subject.Contains("email analyse automatiquement") ||
                                body.Contains("rappelon api") ||
                                body.Contains("analyse automatique par rappelon") ||
                                body.Contains("regex enhanced") ||
                                body.Contains("labels appliques:") ||
                                body.Contains("scores detectes:");
            
            // Check for manual reminder emails (emails you send to yourself)
            bool isManualReminder = fromAddress.Contains("rufusion11@gmail.com") && 
                                   (subject.Contains("rappel") || 
                                    subject.Contains("reminder") || 
                                    subject.Contains("todo") ||
                                    subject.Contains("à faire") ||
                                    subject.Contains("n'oublie") ||
                                    subject.Contains("pense à"));
            
            if (isApiReminder)
            {
                Console.WriteLine($"🔄 Detected API reminder email: {message.Subject}");
            }
            else if (isManualReminder)
            {
                Console.WriteLine($"📝 Detected manual reminder email: {message.Subject}");
            }
            
            return isApiReminder || isManualReminder;
        }

        private EmailScore AnalyzeEmailContent(MimeMessage message)
        {
            var score = new EmailScore();
            string content = GetFullEmailContent(message).ToLower();
            
            Console.WriteLine($"🔍 Analyzing content: {content.Substring(0, Math.Min(200, content.Length))}...");
            
            // Analyze with French regex patterns
            foreach (var category in frenchPatterns)
            {
                Console.WriteLine($"🏷️ Checking category: {category.Key}");
                
                foreach (var pattern in category.Value)
                {
                    var matches = pattern.Matches(content);
                    if (matches.Count > 0)
                    {
                        int points = matches.Count;
                        Console.WriteLine($"✅ Pattern matched {points} times in {category.Key}: {pattern}");
                        
                        // Add matched keywords to the list
                        foreach (Match match in matches)
                        {
                            Console.WriteLine($"   - Found keyword: '{match.Value}'");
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
                            case "fournisseurs":
                                score.FournisseurScore += points;
                                Console.WriteLine($"🏷️ Added {points} points to Fournisseurs score (total: {score.FournisseurScore})");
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
            if (score.FournisseurScore >= 1) 
            {
                score.SuggestedLabels.Add("Fournisseurs");
                Console.WriteLine($"✅ Adding 'Fournisseurs' to suggested labels (score: {score.FournisseurScore})");
            }
            if (score.TransactionScore >= 1) score.SuggestedLabels.Add("Transactions");
            
            Console.WriteLine($"📊 Final scores - Urgent: {score.UrgentScore}, Fournisseurs: {score.FournisseurScore}, Transactions: {score.TransactionScore}");
            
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

        private Task EnsureLabelsExistAsync(ImapClient client)
        {
            // Labels need to be created manually in Gmail web interface
            // This method just logs which labels we expect to use
            string[] requiredLabels = { "Urgent", "Fournisseurs", "Transactions", "Reminder" };
            
            Console.WriteLine($"Expected labels: {string.Join(", ", requiredLabels)}");
            Console.WriteLine("Note: Labels must be created manually in Gmail web interface if they don't exist");
            Console.WriteLine("💡 'Reminder' label will be used for manual reminder emails (archived from inbox)");
            
            return Task.CompletedTask;
        }

        private async Task ApplyLabelsToEmailAsync(IMailFolder inbox, UniqueId uid, List<string> labels)
        {
            try
            {
                Console.WriteLine($"🏷️ Attempting to apply Gmail labels: {string.Join(", ", labels)}");
                
                foreach (string label in labels)
                {
                    try
                    {
                        Console.WriteLine($"🔍 Applying Gmail label: {label}");
                        
                        // Method 1: Use Gmail X-GM-LABELS extension (if available)
                        try
                        {
                            // Try Gmail's native labeling system if supported
                            var gmailFolder = inbox as ImapFolder;
                            if (gmailFolder != null)
                            {
                                Console.WriteLine("✅ Attempting Gmail native labeling...");
                                await gmailFolder.AddLabelsAsync(uid, new[] { label }, true);
                                Console.WriteLine($"✅ Successfully applied Gmail label '{label}' using native method");
                                continue;
                            }
                        }
                        catch (Exception gmailEx)
                        {
                            Console.WriteLine($"⚠️ Gmail native labeling failed: {gmailEx.Message}, trying folder method...");
                        }
                        
                        // Method 2: Try to find label as an IMAP folder and copy email
                        Console.WriteLine("🔍 Searching for label as IMAP folder...");
                        
                        var rootFolder = inbox.ParentFolder?.ParentFolder ?? inbox.ParentFolder;
                        if (rootFolder == null)
                        {
                            Console.WriteLine("❌ Could not access root folder");
                            continue;
                        }
                        
                        // Get all folders from root
                        var allFolders = new List<IMailFolder>();
                        await GetAllFoldersRecursive(rootFolder, allFolders);
                        
                        Console.WriteLine($"📁 Found {allFolders.Count} total folders");
                        
                        // Search for the label folder using multiple patterns
                        IMailFolder? labelFolder = null;
                        
                        // Try exact name match
                        labelFolder = allFolders.FirstOrDefault(f => 
                            f.Name.Equals(label, StringComparison.OrdinalIgnoreCase));
                        
                        // Try full name contains
                        if (labelFolder == null)
                        {
                            labelFolder = allFolders.FirstOrDefault(f => 
                                f.FullName.Contains(label, StringComparison.OrdinalIgnoreCase));
                        }
                        
                        // Try Gmail format
                        if (labelFolder == null)
                        {
                            labelFolder = allFolders.FirstOrDefault(f => 
                                f.FullName.Equals($"[Gmail]/{label}", StringComparison.OrdinalIgnoreCase));
                        }
                        
                        if (labelFolder != null)
                        {
                            Console.WriteLine($"✅ Found label folder: {labelFolder.FullName}");
                            
                            try
                            {
                                // Open the label folder
                                await labelFolder.OpenAsync(FolderAccess.ReadWrite);
                                
                                // Copy the email
                                await inbox.CopyToAsync(uid, labelFolder);
                                Console.WriteLine($"✅ Email copied to '{label}' folder");
                                
                                // Close the folder
                                await labelFolder.CloseAsync();
                            }
                            catch (Exception copyEx)
                            {
                                Console.WriteLine($"❌ Error copying to folder: {copyEx.Message}");
                            }
                        }
                        else
                        {
                            Console.WriteLine($"❌ Label folder '{label}' not found as IMAP folder");
                            Console.WriteLine("📁 Available folders (first 15):");
                            foreach (var folder in allFolders.Take(15))
                            {
                                Console.WriteLine($"   - {folder.FullName} (Name: {folder.Name})");
                            }
                            
                            // Method 3: Try using IMAP STORE command with keywords
                            try
                            {
                                Console.WriteLine($"🏷️ Trying to add '{label}' as IMAP keyword...");
                                var keywords = new HashSet<string> { label };
                                await inbox.AddFlagsAsync(uid, MessageFlags.None, keywords, true);
                                Console.WriteLine($"✅ Added '{label}' as IMAP keyword");
                            }
                            catch (Exception keywordEx)
                            {
                                Console.WriteLine($"❌ Could not add keyword: {keywordEx.Message}");
                                
                                // Method 4: Final fallback - log that labeling failed but continue
                                Console.WriteLine($"⚠️ All labeling methods failed for '{label}' - email analysis was successful but label not applied");
                                Console.WriteLine("💡 SOLUTION: Gmail labels may need to be applied via Gmail API instead of IMAP");
                                Console.WriteLine($"💡 Email was correctly identified as '{label}' - check reminder email for confirmation");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"❌ Error applying label '{label}': {ex.Message}");
                    }
                }
                
                Console.WriteLine("🏷️ Label application process completed");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error in ApplyLabelsToEmailAsync: {ex.Message}");
            }
        }
        
        private async Task GetAllFoldersRecursive(IMailFolder folder, List<IMailFolder> allFolders)
        {
            try
            {
                allFolders.Add(folder);
                var subfolders = await folder.GetSubfoldersAsync();
                foreach (var subfolder in subfolders)
                {
                    await GetAllFoldersRecursive(subfolder, allFolders);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Error accessing folder {folder.Name}: {ex.Message}");
            }
        }

        private async Task SendReminderEmailAsync(string subject, string body)
        {
            try
            {
                dynamic? config = JsonConvert.DeserializeObject(File.ReadAllText(configPath));
                if (config == null) 
                {
                    Console.WriteLine("❌ Failed to load config for SMTP");
                    return;
                }
                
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