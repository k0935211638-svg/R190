namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Pure data model for a single IO channel. No INotifyPropertyChanged.
    /// Observable version (ObservableIoChannel) lives in InterfaceAdapters/WPF-Common layer.
    /// </summary>
    public class IoChannel
    {
        public string Name { get; set; }
        public int DoAddress { get; set; }
        public bool DoValue { get; set; }
        public int DiAddress { get; set; }
        public bool DiValue { get; set; }

        public IoChannel() { }

        public IoChannel(string name, int doAddress, int diAddress)
        {
            Name = name;
            DoAddress = doAddress;
            DiAddress = diAddress;
        }
    }
}
