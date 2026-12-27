namespace BakeryPay.Backend.Services.FacialBiometrics;

public sealed record FacialTemplate(byte[] Embedding, decimal Quality)
{
    public double? EstimatedHeadWidth { get; init; }
}
