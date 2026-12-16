using System.Text.Json;
using Microsoft.Extensions.Options;

namespace api.Payments;

public record ToyyibPayTransaction(
    string? BillpaymentStatus,
    string? BillpaymentAmount,
    string? BillExternalReferenceNo,
    string? BillpaymentInvoiceNo,
    string? BillpaymentChannel
);

public class ToyyibPayClient(HttpClient http, IOptions<ToyyibPayOptions> options)
{
    public async Task<List<ToyyibPayTransaction>> GetBillTransactionsAsync(string billCode, CancellationToken ct)
    {
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["billCode"] = billCode,
            ["userSecretKey"] = options.Value.SecretKey,
        });

        using var response = await http.PostAsync("index.php/api/getBillTransactions", form, ct);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(ct);

        try
        {
            return JsonSerializer.Deserialize<List<ToyyibPayTransaction>>(body, JsonSerializerOptions.Web) ?? [];
        }
        catch (JsonException)
        {
            // ToyyibPay Answers 200 even for errors, sometimes with plain text.
            throw new HttpRequestException($"Unexpected answer from ToyyibPay: { body[..Math.Min(body.Length, 200)]}");
        }
    }
    
}
