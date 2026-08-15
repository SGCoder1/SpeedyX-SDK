using DOS.SDK.System;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace sgvmemulator
{
    partial class Form1
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                base.OnPaint(e);
            }
            catch (Exception ex)
            {
                _firstStartTimer.Dispose();
                MessageBox.Show(
                    ex.Message,
                    "Exception",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                    );

#if DEBUG
                DebuggerForm.Break();
#endif
                Environment.Exit(ex.HResult);
            }
        }


        private void Form1_Click(object sender, EventArgs e)
        {
            Cursor = null;
        }

        private void ev_form_close(object sender, FormClosingEventArgs e)
        {
            _firstStartTimer.Dispose();
            _baseEmulator?.Dispose();
        }

        private void ev_shown(object? sender, EventArgs e)
        {
            if (_baseEmulator == null)
            {
                return;
            }

            _firstStartTimer.Tick += (s, e) =>
            {
                Invocation.TryInvoke(_baseEmulator.RunExecutable);
                _firstStartTimer.Stop();
            };

            _firstStartTimer.Interval = 4_000;
            _firstStartTimer.Start();
        }
    }
}
