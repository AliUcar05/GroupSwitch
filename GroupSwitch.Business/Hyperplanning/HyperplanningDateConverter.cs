namespace GroupSwitch.Business.Hyperplanning
{
    public static class HyperplanningDateConverter
    {
        public static readonly DateTime FirstMonday = new(2026, 9, 14);

        public static (DateTime Start, DateTime End) Convert(int week, int position, int duration)
        {
            if (week is < 1 or > 55 || position is < 0 or >= 392 || duration <= 0 ||
                position % 56 + duration > 56)
            {
                throw new ArgumentException("Invalid Hyperplanning week, position, or duration.");
            }

            int day = position / 56;
            int quarterHour = position % 56;

            DateTime start = FirstMonday.AddDays((week - 1) * 7 + day)
                .AddHours(8)
                .AddMinutes(quarterHour * 15);

            return (start, start.AddMinutes(duration * 15));
        }
    }
}
