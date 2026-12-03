using System;
using System.Globalization;
using System.Text;

namespace Labelwright.Zpl;

internal static class ClockFormatter
{
    private static readonly string[] Weekdays = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
    private static readonly string[] Months = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

    public static string Apply(string text, char primary, char secondary, char tertiary, DateTime primaryTime, DateTime secondaryTime, DateTime tertiaryTime)
    {
        var builder = new StringBuilder(text.Length + 16);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            DateTime time;
            if (c == primary)
            {
                time = primaryTime;
            }
            else if (c == secondary)
            {
                time = secondaryTime;
            }
            else if (c == tertiary)
            {
                time = tertiaryTime;
            }
            else
            {
                builder.Append(c);
                continue;
            }

            if (i + 1 < text.Length && TryFormat(text[i + 1], time, builder))
            {
                i++;
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    public static DateTime Offset(DateTime baseTime, int months, int days, int years, int hours, int minutes, int seconds)
    {
        try
        {
            DateTime result = baseTime.AddYears(years).AddMonths(months).AddDays(days).AddHours(hours).AddMinutes(minutes).AddSeconds(seconds);
            return result;
        }
        catch (ArgumentOutOfRangeException)
        {
            return baseTime;
        }
    }

    private static bool TryFormat(char code, DateTime time, StringBuilder builder)
    {
        var culture = CultureInfo.InvariantCulture;
        int weekday = (int)time.DayOfWeek;
        int dayOfYear = time.DayOfYear - 1;
        switch (code)
        {
            case 'a':
                builder.Append(Weekdays[weekday], 0, 3);
                return true;
            case 'A':
                builder.Append(Weekdays[weekday]);
                return true;
            case 'b':
                builder.Append(Months[time.Month - 1], 0, 3);
                return true;
            case 'B':
                builder.Append(Months[time.Month - 1]);
                return true;
            case 'd':
                builder.Append(time.Day.ToString("00", culture));
                return true;
            case 'H':
                builder.Append(time.Hour.ToString("00", culture));
                return true;
            case 'I':
                builder.Append((time.Hour % 12 == 0 ? 12 : time.Hour % 12).ToString("00", culture));
                return true;
            case 'j':
                builder.Append(time.DayOfYear.ToString("000", culture));
                return true;
            case 'm':
                builder.Append(time.Month.ToString("00", culture));
                return true;
            case 'M':
                builder.Append(time.Minute.ToString("00", culture));
                return true;
            case 'p':
                builder.Append(time.Hour < 12 ? "AM" : "PM");
                return true;
            case 'S':
                builder.Append(time.Second.ToString("00", culture));
                return true;
            case 'U':
                builder.Append(((dayOfYear + 7 - weekday) / 7).ToString("00", culture));
                return true;
            case 'w':
                builder.Append(weekday.ToString(culture));
                return true;
            case 'W':
                builder.Append(((dayOfYear + 7 - ((weekday + 6) % 7)) / 7).ToString("00", culture));
                return true;
            case 'y':
                builder.Append((time.Year % 100).ToString("00", culture));
                return true;
            case 'Y':
                builder.Append(time.Year.ToString("0000", culture));
                return true;
            default:
                return false;
        }
    }
}
