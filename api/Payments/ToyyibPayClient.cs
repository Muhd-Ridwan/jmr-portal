using System.Globalization;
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

public record NewBill(
    string Reference, string Title, string Description, decimal Amount, string PayerName, string PayerEmail, string PayerPhone, DateTime ExpiresAtUtc);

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
            // ToyyibPay answers 200 even for errors, sometimes with plain text.
            throw new HttpRequestException($"Unexpected answer from ToyyibPay: {body[..Math.Min(body.Length, 200)]}");
        }
    }

    public async Task<string> CreateBillAsync(NewBill bill, CancellationToken ct)
    {
        var settings = options.Value;
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["userSecretKey"] = settings.SecretKey,
            ["categoryCode"] = settings.CategoryCode,
            ["billName"] = bill.Title, // only letters, numbers, space and _ are allowed
            ["billDescription"] = bill.Description,
            ["billPriceSetting"] = "1", // fixed amount
            ["billPayorInfo"] = "1",
            ["billAmount"] = ((int)(bill.Amount * 100)).ToString(), // cents
            ["billReturnUrl"] = settings.ReturnUrl,
            ["billCallbackUrl"] = settings.CallbackUrl,
            ["billExternalReferenceNo"] = bill.Reference,
            ["billTo"] = bill.PayerName,
            ["billEmail"] = bill.PayerEmail,
            ["billPhone"] = bill.PayerPhone,
            ["billPaymentChannel"] = "0", // FPX
            // Malaysia time
            ["billExpiryDate"] = bill.ExpiresAtUtc.AddHours(8).ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture),
        });

        using var response = await http.PostAsync("index.php/api/createBill", form, ct);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(ct);

        try
        {
            var result = JsonSerializer.Deserialize<List<CreatedBill>>(body, JsonSerializerOptions.Web);
            var code = result?.FirstOrDefault()?.BillCode;
            if (!string.IsNullOrEmpty(code)) return code;
        }
        catch (JsonException) { } // errors can be plain text

        throw new HttpRequestException($"ToyyibPay refused the bill: {body[..Math.Min(body.Length, 200)]}");
    }

    private record CreatedBill(string? BillCode);
}