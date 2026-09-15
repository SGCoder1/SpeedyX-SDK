using DOS.SDK;
using DOS.SDK.Runtime;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace sgvmemulator
{
    public partial class Form1 : Form
    {
        private readonly Emulator? _baseEmulator;
        private readonly Timer _firstStartTimer = new();

        internal Form1() : this(Environment.GetCommandLineArgs())
        {
            this.Shown += ev_shown;
        }

        Form1(string[] args)
        {
            InitializeComponent();

            int diskIndex = args.IndexOf("--disk");
            int debugIndex = args.IndexOf("--debug");

            if (diskIndex < 0)
            {
                MessageBox.Show(
                    "No arguments were specified. System could not run.", 
                    "Virtual Runtime Error -- CODE 0x0002",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Environment.Exit(2);
            }

            if (!File.Exists(args[diskIndex + 1]))
            {
                MessageBox.Show(
                    "The specified disk does not exist. System could not run.", 
                    "Virtual Runtime Error -- CODE 0x0001",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Environment.Exit(1);
            }
            
            Interop.StdLib.Is32BitMode = true;

            ClientSize = new(192 * Emulator.TileSize, 128 * Emulator.TileSize);
            MinimumSize = ClientSize;
            MaximumSize = ClientSize;

            _baseEmulator = new(this, 64, args[diskIndex + 1], "bios16.rom", "charset8x8.rom");
        }
    }
}
