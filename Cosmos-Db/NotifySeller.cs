using CustomerModels;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using SendGrid;
using SendGrid.Helpers.Mail;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.Encodings.Web;
using System.Net.Mail;

public class NotifySeller
{
    private readonly SendGridClient _sendGridClient;
    private readonly ILogger _logger;

    public NotifySeller(SendGridClient sendGridClient, ILogger<NotifySeller> logger)
    {
        _sendGridClient = sendGridClient;
        _logger = logger;
    }

    [Function("NotifySalesRep")]
    public async Task Run(
        [CosmosDBTrigger(
            databaseName: "CustomerDB",
            containerName: "customers",
            Connection = "CosmosDBConnection",
            CreateLeaseContainerIfNotExists = true,
            LeaseContainerName = "leases")] IReadOnlyList<Customer> input,
        FunctionContext context)
    {
        var logger = context.GetLogger("NotifySalesRep");

        if (input == null || input.Count == 0)
        {
            logger.LogInformation("Trigger aktiverades men inga ändringar att behandla.");
            return;
        }

        logger.LogInformation($"Trigger aktiverades med {input.Count} kund(er).");

        foreach (var customer in input)
        {
            try
            {
                logger.LogInformation($"Bearbetar kund: {customer.Name}, ID: {customer.id}");

                var seller = customer.SalesRepresentative;

                var sellerEmail = seller?.Email;
                var sellerName = seller?.Name ?? "Säljare";
                var sellerPhone = seller?.Phone ?? "Ej angivet";

                if (string.IsNullOrWhiteSpace(sellerEmail))
                {
                    logger.LogWarning($"Ingen e-post för ansvarig säljare på kund {customer.id}. Hoppar över mejl.");
                    continue;
                }


                string htmlContent = $@"
                    <h3>En kund har registrerats eller uppdaterats</h3>
                    <p><strong>Kunduppgifter:</strong></p>
                    <ul>
                        <li><strong>Namn:</strong> {HtmlEncode(customer.Name)}</li>
                        <li><strong>Titel:</strong> {HtmlEncode(customer.Title ?? "Ej angivet")}</li>
                        <li><strong>Telefon:</strong> {HtmlEncode(customer.Phone ?? "Ej angivet")}</li>
                        <li><strong>Email:</strong> {HtmlEncode(customer.Email ?? "Ej angivet")}</li>
                        <li><strong>Adress:</strong> {HtmlEncode(customer.Address ?? "Ej angivet")}</li>
                    </ul>
                    <p><strong>Ansvarig säljare:</strong></p>
                    <ul>
                        <li><strong>Namn:</strong> {HtmlEncode(sellerName)}</li>
                        <li><strong>Email:</strong> {HtmlEncode(sellerEmail)}</li>
                        <li><strong>Telefon:</strong> {HtmlEncode(sellerPhone)}</li>
                    </ul>";

                var email = new SendGridMessage
                {
                    From = new EmailAddress("erik.wallen3@gmail.com", "Customer System"),
                    Subject = $"Ny eller uppdaterad kund: {customer.Name}",
                    HtmlContent = htmlContent
                };


                email.AddTo(new EmailAddress(sellerEmail, sellerName));

                if (!string.Equals(sellerEmail, "erik.wallen2@gmail.com", StringComparison.OrdinalIgnoreCase))
                {
                    email.AddBcc(new EmailAddress("erik.wallen2@gmail.com", "Erik Wallén"));
                }


                email.ReplyTo = new EmailAddress("erik.wallen2@gmail.com", "Erik Wallén");

                var response = await _sendGridClient.SendEmailAsync(email);

                if (response.IsSuccessStatusCode)
                {
                    logger.LogInformation($"E-post skickad till {sellerEmail} för kund {customer.Name}");
                }
                else
                {
                    var errorBody = await response.Body.ReadAsStringAsync();
                    logger.LogError($"Misslyckades skicka e-post: {response.StatusCode} - {errorBody}");
                }
            }
            catch (Exception ex)
            {
                logger.LogError($"Fel vid bearbetning av kund {customer.Name}: {ex.Message}");
            }
        }
    }


    private static string HtmlEncode(string value)
    {
        return HtmlEncoder.Default.Encode(value);
    }
}