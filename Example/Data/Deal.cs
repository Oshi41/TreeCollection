namespace TreeCollection.Example
{
    public class Deal
    {
        public string Id { get; set; }
        public string ParentId { get; set; }
        public string Platform { get; set; }
        public string Client { get; set; }
        public string Product { get; set; }
        public decimal Amount { get; set; }
        public TradeLeg FarLeg { get; set; }
        public TradeLeg NearLeg { get; set; }
    }
}