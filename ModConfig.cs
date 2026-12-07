namespace SeedBox
{
    /// <summary>The player-editable mod settings.</summary>
    public sealed class ModConfig
    {
        /// <summary>The gold price of one seed box in Pierre's shop.</summary>
        public int ShopPrice { get; set; } = 10000;

        /// <summary>Write a short message to the SMAPI log when the box is opened.</summary>
        public bool DebugLogging { get; set; } = false;
    }
}
