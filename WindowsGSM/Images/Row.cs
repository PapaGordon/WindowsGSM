namespace WindowsGSM.Images
{
    class Row
    {
        public string Image { get; set; }
        public string Name { get; set; }

        // Screen readers and typing in the list go by this
        public override string ToString() => Name;
    }
}