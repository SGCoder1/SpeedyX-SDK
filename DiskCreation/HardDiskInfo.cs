using System.IO;
using System.IO.Compression;
using System.Text;

namespace DiskCreation
{
    public sealed class HardDiskInfo
    {
        private readonly string _name;
        private readonly string _fileText;
        private readonly VolumeID _vol;

        public string Name => _name;
        public string Contnet => _fileText;
        public VolumeID Volume => _vol;

        public HardDiskInfo(string name, string content)
        {
            _name = name;
            _fileText = content;
            _vol = VolumeID.GenerateID();
        }


    }

    public static class HardDisk
    {
        public static int Assemble(string outputFile, params HardDiskInfo[] disks)
        {
            using var ms = new MemoryStream();
            using ZipArchive archive = new(ms, ZipArchiveMode.Create);

            foreach (var d in disks) AddFile(archive, d.Name, d.Contnet);
            
            string headtxt = "This can only be run on an SGVM environment.";
            uint[] header = [0x01ff,
                0x01fa,
                0x9e80,
                0xa400,
                0x67ab,
                0x8398,
                0x6599,
                0xa25b,
                0x5c10,
                0x9901,
                0x10ff,
                0xacdd,
                0x5300,
                0x60a2,
                0x1033,
                0x1ffb];
            using BinaryWriter writer = new(new FileStream(outputFile, FileMode.Create));
            writer.Write("SGVM ");
            foreach (var h in header) writer.Write(h);
            writer.Write(headtxt);
            foreach (var s in ms.ToArray()) writer.Write(s);
            
            return 0;
        }

        private static void AddFile(ZipArchive archive, string entryName, string content)
        {
            var entry = archive.CreateEntry(entryName);
            using var entryStreamWriter = new BinaryWriter(entry.Open());
            entryStreamWriter.Write(content);
        }
    }

    public sealed class VolumeID
    {
        private string _identifier;
        internal string ID => _identifier;

        private VolumeID(string id) => _identifier = id;

        internal static VolumeID GenerateID()
        {
            // Define the lengths of the sequences
            int leftAndRightLength = 4; // Adjust as needed
            int middleLength = 2; // Adjust as needed

            // Generate the sequences with random characters
            string leftSequence = GenerateRandomSequence(leftAndRightLength);
            string middleSequence = GenerateRandomSequence(middleLength);
            string rightSequence = GenerateRandomSequence(leftAndRightLength);

            // Concatenate the sequences according to the pattern
            string output = $"{leftSequence}-{middleSequence}-{rightSequence}";
            return new(output);
        }

        static string GenerateRandomSequence(int length)
        {
            const string validCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            StringBuilder seq = new(length);

            var random = new Random();
            for (int i = 0; i < length; i++) seq.Append(validCharacters[random.Next(validCharacters.Length)]);
            return seq.ToString();
        }
    }
}
