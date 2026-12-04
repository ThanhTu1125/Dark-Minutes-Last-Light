public enum StatModType
{
    Flat = 100,        // Cộng thẳng vào BaseValue: (Base + Sum(Flat))
    PercentAdd = 200,  // Cộng dồn phần trăm: * (1 + Sum(PercentAdd))
    PercentMult = 300  // Nhân dồn độc lập: * Product(1 + PercentMult)
}
