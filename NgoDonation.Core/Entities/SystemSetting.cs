namespace NgoDonation.Core.Entities;

public class SystemSetting
{
    public int SettingId { get; set; }
    public string KeyName { get; set; } = string.Empty;
    public string KeyValue { get; set; } = string.Empty;
}
