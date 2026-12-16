namespace api.Payments;

public class ToyyibPayOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string CategoryCode {  get; set; } = string.Empty;
    public string ReturnUrl {  get; set; } = string.Empty;
    public string CallbackUrl {  get; set; } = string.Empty; // WHERE TOYYIB PAY CALLS
    public string PayerEmail { get; set; } = string.Empty;
}