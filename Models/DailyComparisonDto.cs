namespace PeopleCounterDesktop.Models
{
    public class DailyComparisonDto
    {
        public string DeviceId { get; set; }
        public string Location { get; set; }
        public string SubLocation { get; set; }
        public DateTime Hour { get; set; }
        public int RawIn { get; set; }
        public int RawOut { get; set; }
        public int RawInside { get; set; }
        public int DisplayIn { get; set; }
        public int DisplayOut { get; set; }
        public int DisplayInside { get; set; }
    }
}
