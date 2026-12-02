namespace RP0
{
    public enum MaintenancePeriod { Day, Month, Year };

    public static class MaintenancePeriodExtensions
    {
        public static double Days(this MaintenancePeriod period)
        {
            return period switch
            {
                MaintenancePeriod.Day => 1d,
                MaintenancePeriod.Month => 30d,
                MaintenancePeriod.Year => 365.25d,
                _ => 0d,
            };
        }
    }
}
