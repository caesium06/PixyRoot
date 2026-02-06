using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Pixyroot
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        TextBox log;
        Panel statusPanel;
        Label statusLabel;
        FlowLayoutPanel btnPanel;
        Button checkDeviceBtn, unlockBtn, installMagiskBtn, patchBtn, flashBtn, verifyBtn;
        Button directBootBtn, factoryBtn, openDownloadBtn, openMagiskBtn;
        string platformToolsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "platform-tools");
        string bootImgPath = "";
        string deviceCode = "";
        bool isDeviceConnected = false;
        bool isBootloaderUnlocked = false;
        bool isImagePatched = false;
        bool isMagiskInstalled = false;

        public MainForm()
        {
            Text = "Pixyroot - Root Your Pixel";
            Width = 900; Height = 900;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            // Status Panel at top
            statusPanel = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = System.Drawing.Color.DarkGreen, Padding = new Padding(10) };
            statusLabel = new Label { Dock = DockStyle.Fill, ForeColor = System.Drawing.Color.White, Font = new System.Drawing.Font("Arial", 12, System.Drawing.FontStyle.Bold), Text = "🔍 Checking device..." };
            statusPanel.Controls.Add(statusLabel);

            // Button panel
            btnPanel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 600, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(10), AutoScroll = false };
            
            // Section 1: Device
            btnPanel.Controls.Add(MakeLabel("STEP 1: CONNECT & VERIFY DEVICE"));
            checkDeviceBtn = MakeButton("✓ Check Device Connection", CheckDevice, true);
            btnPanel.Controls.Add(checkDeviceBtn);

            // Section 2: Unlock
            btnPanel.Controls.Add(MakeLabel("STEP 2: UNLOCK BOOTLOADER (Wipes Data)"));
            unlockBtn = MakeButton("⚠ Unlock Bootloader", UnlockBootloader, false);
            btnPanel.Controls.Add(unlockBtn);

            // Section 3: Get Boot Image
            btnPanel.Controls.Add(MakeLabel("STEP 3: OBTAIN BOOT IMAGE"));
            
            var bootRow2 = new Panel { Width = 850, Height = 35 };
            directBootBtn = new Button { Text = "📂 Select boot.img Directly", Width = 850, Height = 30, Left = 0 };
            directBootBtn.Click += async (s, e) => { directBootBtn.Enabled = false; await SelectBootImageDirectly(); directBootBtn.Enabled = true; };
            bootRow2.Controls.Add(directBootBtn);
            btnPanel.Controls.Add(bootRow2);

            var orLabel1 = new Label { Text = "— or —", Width = 850, Height = 20, TextAlign = System.Drawing.ContentAlignment.MiddleCenter, Font = new System.Drawing.Font("Arial", 9, System.Drawing.FontStyle.Italic), ForeColor = System.Drawing.Color.Gray };
            btnPanel.Controls.Add(orLabel1);

            var bootRow1 = new Panel { Width = 850, Height = 35 };
            factoryBtn = new Button { Text = "📦 Extract from Factory Image ZIP", Width = 700, Height = 30, Left = 0 };
            factoryBtn.Click += async (s, e) => { factoryBtn.Enabled = false; await ExtractFactoryImage(); factoryBtn.Enabled = true; };
            bootRow1.Controls.Add(factoryBtn);
            
            openDownloadBtn = new Button { Text = "Get ZIP", Width = 140, Height = 30, Left = 705, Font = new System.Drawing.Font("Arial", 9), BackColor = System.Drawing.Color.DarkBlue, ForeColor = System.Drawing.Color.White };
            openDownloadBtn.Click += async (s, e) => { openDownloadBtn.Enabled = false; await OpenOtaPageSimple(); openDownloadBtn.Enabled = true; };
            bootRow1.Controls.Add(openDownloadBtn);
            btnPanel.Controls.Add(bootRow1);

            // Section 4: Download & Install Magisk
            btnPanel.Controls.Add(MakeLabel("STEP 4: INSTALL MAGISK"));
            var magiskRow = new Panel { Width = 850, Height = 35 };
            installMagiskBtn = new Button { Text = "⚙ Install Magisk APK on Device", Width = 700, Height = 30, Left = 0 };
            installMagiskBtn.Click += async (s, e) => { installMagiskBtn.Enabled = false; await InstallMagisk(); installMagiskBtn.Enabled = true; };
            magiskRow.Controls.Add(installMagiskBtn);
            
            openMagiskBtn = new Button { Text = "Download Magisk", Width = 140, Height = 30, Left = 705, Font = new System.Drawing.Font("Arial", 9), BackColor = System.Drawing.Color.DarkBlue, ForeColor = System.Drawing.Color.White };
            openMagiskBtn.Click += async (s, e) => { openMagiskBtn.Enabled = false; await DownloadMagiskPage(); openMagiskBtn.Enabled = true; };
            magiskRow.Controls.Add(openMagiskBtn);
            btnPanel.Controls.Add(magiskRow);

            // Section 5: Patch Image
            btnPanel.Controls.Add(MakeLabel("STEP 5: PATCH BOOT IMAGE WITH MAGISK"));
            patchBtn = MakeButton("🔧 Push boot.img and Open Magisk for Patching", PatchBootImageStep, false);
            btnPanel.Controls.Add(patchBtn);

            // Section 6: Flash
            btnPanel.Controls.Add(MakeLabel("STEP 6: FLASH PATCHED IMAGE"));
            flashBtn = MakeButton("⚡ Flash to Device", FlashBoot, false);
            btnPanel.Controls.Add(flashBtn);

            // Section 7: Verify
            btnPanel.Controls.Add(MakeLabel("STEP 7: VERIFY ROOT"));
            verifyBtn = MakeButton("✅ Verify Root Status", VerifyRoot, true);
            btnPanel.Controls.Add(verifyBtn);

            // Log area (Add FIRST for proper docking order)
            log = new TextBox { Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, ReadOnly = true, BackColor = System.Drawing.Color.Black, ForeColor = System.Drawing.Color.LimeGreen, Font = new System.Drawing.Font("Courier New", 8) };

            // Disclaimer footer
            var disclaimerPanel = new Panel { Dock = DockStyle.Bottom, Height = 44, BackColor = System.Drawing.Color.FromArgb(45, 45, 48), Padding = new Padding(8, 4, 8, 4) };
            var disclaimerLabel = new Label {
                Dock = DockStyle.Fill,
                Text = "Disclaimer: Use at your own risk. This tool is provided \"as is\" without warranty. Rooting may void your device warranty. You are solely responsible for any consequences. Not affiliated with Google or Magisk.",
                ForeColor = System.Drawing.Color.Gray,
                Font = new System.Drawing.Font("Segoe UI", 8),
                AutoSize = false,
                TextAlign = System.Drawing.ContentAlignment.MiddleCenter
            };
            disclaimerPanel.Controls.Add(disclaimerLabel);

            // Add controls: console fills, then buttons and status stack on top
            Controls.Add(log);
            Controls.Add(disclaimerPanel);
            Controls.Add(btnPanel);
            Controls.Add(statusPanel);
            
            this.Load += (s, e) => {
                Log("🚀 Pixyroot Ready! Connect your Pixel device with USB Debugging enabled.");
                Log("⚠️  IMPORTANT: Unlocking bootloader will WIPE your device data!");
                AutoCheckDevice();
            };
        }

        Label MakeLabel(string text)
        {
            return new Label { Text = text, Height = 28, AutoSize = false, Width = 850, Font = new System.Drawing.Font("Arial", 10, System.Drawing.FontStyle.Bold), ForeColor = System.Drawing.Color.DarkGray };
        }

        Button MakeButton(string text, Func<Task> action, bool enabled)
        {
            var btn = new Button { Text = text, Width = 850, Height = 35, Enabled = enabled, Font = new System.Drawing.Font("Arial", 10) };
            btn.Click += async (s, e) => { btn.Enabled = false; await action(); btn.Enabled = true; };
            return btn;
        }

        void Log(string msg) => log.Invoke((Action)(() => log.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\r\n")));

        void UpdateStatus(string status, System.Drawing.Color color)
        {
            statusLabel.Invoke((Action)(() => { statusLabel.Text = status; statusPanel.BackColor = color; }));
        }

        void AutoCheckDevice()
        {
            Task.Run(async () => {
                bool lastConnected = false;
                while (true) {
                    string output = Run("adb", "devices");
                    bool connected = output.Contains("\tdevice") && !output.Contains("unauthorized");
                    
                    if (connected != lastConnected) {
                        isDeviceConnected = connected;
                        if (connected) {
                            lastConnected = true;
                            // Print device details
                            deviceCode = Run("adb", "shell getprop ro.product.device").Trim();
                            string build = Run("adb", "shell getprop ro.build.display.id").Trim();
                            string model = Run("adb", "shell getprop ro.product.model").Trim();
                            string manufacturer = Run("adb", "shell getprop ro.product.manufacturer").Trim();
                            string apiLevel = Run("adb", "shell getprop ro.build.version.sdk").Trim();
                            string androidVersion = Run("adb", "shell getprop ro.build.version.release").Trim();
                            
                            Log("═══════════════════════════════════════════");
                            Log($"✅ Device Connected!");
                            Log("═══════════════════════════════════════════");
                            Log($"Device Code:    {deviceCode.ToUpper()}");
                            Log($"Model:          {model}");
                            Log($"Manufacturer:   {manufacturer}");
                            Log($"Build ID:       {build}");
                            Log($"Android Version: {androidVersion}");
                            Log($"API Level:      {apiLevel}");
                            Log("═══════════════════════════════════════════");
                            Log($"");
                            Log($"📥 DOWNLOAD FACTORY IMAGE:");
                            Log($"   Go to: developers.google.com/android/images");
                            Log($"   Find and download: {build}");
                            Log($"   This is the exact version for your device");
                            Log($"");
                            
                            UpdateStatus($"✅ {deviceCode.ToUpper()} Ready", System.Drawing.Color.DarkGreen);
                            checkDeviceBtn.Invoke((Action)(() => checkDeviceBtn.Enabled = false));

                            // Check bootloader locked state and update Unlock button (disable if already unlocked)
                            try {
                                string bl = Run("adb", "shell getprop ro.boot.flash.locked").Trim();
                                bool unlocked = false;
                                if (!string.IsNullOrEmpty(bl) && (bl == "0" || bl.Equals("false", StringComparison.OrdinalIgnoreCase))) unlocked = true;
                                isBootloaderUnlocked = unlocked;

                                unlockBtn.Invoke((Action)(() => {
                                    if (isBootloaderUnlocked) {
                                        unlockBtn.Text = "✅ Bootloader Unlocked";
                                        unlockBtn.Enabled = false;
                                    } else {
                                        unlockBtn.Text = "⚠ Unlock Bootloader";
                                        unlockBtn.Enabled = true;
                                    }
                                }));

                                // Check Magisk installation and update Install Magisk button
                                RefreshMagiskInstallState();
                            } catch {
                                // On any error, leave button enabled so user can manually check/unlock
                                unlockBtn.Invoke((Action)(() => { unlockBtn.Text = "⚠ Unlock Bootloader"; unlockBtn.Enabled = true; }));
                            }
                        } else {
                            lastConnected = false;
                            isDeviceConnected = false;
                            isBootloaderUnlocked = false;
                            UpdateStatus("⚠️ No Device Detected - Connect your Pixel", System.Drawing.Color.DarkOrange);
                            checkDeviceBtn.Invoke((Action)(() => checkDeviceBtn.Enabled = true));
                            unlockBtn.Invoke((Action)(() => { unlockBtn.Enabled = false; unlockBtn.Text = "⚠ Unlock Bootloader"; }));
                            installMagiskBtn.Invoke((Action)(() => { installMagiskBtn.Text = "⚙ Install Magisk APK on Device"; installMagiskBtn.Enabled = true; }));
                            Log("⚠️ Device disconnected");
                        }
                    }
                    await Task.Delay(2000);
                }
            });
        }

        // ---------- CORE TASKS ----------

        async Task CheckDevice()
        {
            string output = Run("adb", "devices");
            if (output.Contains("unauthorized")) {
                Log("❌ Device unauthorized. Check your phone and click 'Allow' for USB Debugging.");
                UpdateStatus("⚠️ Authorization Needed", System.Drawing.Color.DarkOrange);
                return;
            }
            if (!output.Contains("\tdevice")) {
                Log("❌ No device found. Enable USB Debugging in Settings > Developer Options.");
                UpdateStatus("❌ No Device", System.Drawing.Color.DarkRed);
                return;
            }

            deviceCode = Run("adb", "shell getprop ro.product.device").Trim();
            string build = Run("adb", "shell getprop ro.build.display.id").Trim();
            string model = Run("adb", "shell getprop ro.product.model").Trim();
            string manufacturer = Run("adb", "shell getprop ro.product.manufacturer").Trim();
            string apiLevel = Run("adb", "shell getprop ro.build.version.sdk").Trim();
            string androidVersion = Run("adb", "shell getprop ro.build.version.release").Trim();
            
            Log("═══════════════════════════════════════════");
            Log($"✅ Device Connected!");
            Log("═══════════════════════════════════════════");
            Log($"Device Code:    {deviceCode.ToUpper()}");
            Log($"Model:          {model}");
            Log($"Manufacturer:   {manufacturer}");
            Log($"Build ID:       {build}");
            Log($"Android Version: {androidVersion}");
            Log($"API Level:      {apiLevel}");
            Log("═══════════════════════════════════════════");
            Log($"");
            Log($"📥 DOWNLOAD FACTORY IMAGE:");
            Log($"   Go to: developers.google.com/android/images");
            Log($"   Find and download: {build}");
            Log($"   This is the exact version for your device");
            Log($"");
            
            UpdateStatus($"✅ {deviceCode.ToUpper()} Ready", System.Drawing.Color.DarkGreen);
            isDeviceConnected = true;
            unlockBtn.Enabled = true;
            RefreshMagiskInstallState();
        }

        void RefreshMagiskInstallState()
        {
            try {
                string output = Run("adb", "shell pm list packages com.topjohnwu.magisk");
                isMagiskInstalled = !string.IsNullOrWhiteSpace(output) && output.Trim().Contains("com.topjohnwu.magisk");
            } catch {
                isMagiskInstalled = false;
            }
            installMagiskBtn.Invoke((Action)(() => {
                if (isMagiskInstalled) {
                    installMagiskBtn.Text = "✓ Magisk Already Installed";
                    installMagiskBtn.Enabled = false;
                } else {
                    installMagiskBtn.Text = "⚙ Install Magisk APK on Device";
                    installMagiskBtn.Enabled = true;
                }
            }));
        }

        async Task UnlockBootloader()
        {
            Log("⚠️ IMPORTANT: This will WIPE your device data!");
            Log("Confirm on your phone screen to proceed with unlock...");
            Log("Rebooting to bootloader...");
            Run("adb", "reboot bootloader");
            await Task.Delay(5000);
            
            string status = Run("fastboot", "getvar unlocked");
            if (status.Contains("yes")) {
                Log("✅ Bootloader is already unlocked. Rebooting...");
                Run("fastboot", "reboot");
                isBootloaderUnlocked = true;
                UpdateStatus("✅ Bootloader Unlocked", System.Drawing.Color.DarkGreen);
                flashBtn.Enabled = true;
            } else {
                Log("⚠️ Check phone screen to confirm UNLOCK. (Volume keys + Power)");
                Run("fastboot", "flashing unlock");
                isBootloaderUnlocked = true;
                flashBtn.Enabled = true;
            }
        }

        async Task DownloadFactoryImage()
        {
            Log("📥 Opening Google Factory Images page...");
            Process.Start(new ProcessStartInfo("https://developers.google.com/android/images") { UseShellExecute = true });
            Log("👉 Download your device's factory image ZIP file.");
        }

        async Task OpenOtaPageSimple()
        {
            Log("📥 Opening Google Factory Images page...");
            Process.Start(new ProcessStartInfo("https://developers.google.com/android/images") { UseShellExecute = true });
        }

        async Task ExtractFactoryImage()
        {
            if (!isDeviceConnected) {
                Log("❌ Device not connected. Run Step 1 first.");
                return;
            }

            var dlg = new OpenFileDialog { Filter = "Factory Image ZIP|*.zip" };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            await ExtractFactoryImageAsync(dlg.FileName);
        }

        async Task ExtractFactoryImageAsync(string zipPath)
        {
            try {
                string workDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "work");
                if (Directory.Exists(workDir)) Directory.Delete(workDir, true);
                Directory.CreateDirectory(workDir);

                Log("📦 Extracting factory image (this may take a moment)...");
                UpdateStatus("⏳ Extracting...", System.Drawing.Color.DarkOrange);

                await Task.Run(() => {
                    ZipFile.ExtractToDirectory(zipPath, workDir);
                });

                Log("✅ Extracted main archive");
                
                // Find and extract inner image zip
                var innerZip = Directory.GetFiles(workDir, "image-*.zip", SearchOption.AllDirectories).FirstOrDefault();
                if (innerZip != null) {
                    Log("📦 Extracting boot images...");
                    await Task.Run(() => {
                        ZipFile.ExtractToDirectory(innerZip, Path.Combine(workDir, "img"), true);
                    });

                    bootImgPath = Directory.GetFiles(Path.Combine(workDir, "img"), "*boot.img")
                                   .OrderByDescending(f => f.Contains("init_boot")).FirstOrDefault();

                    if (!string.IsNullOrEmpty(bootImgPath)) {
                        Log($"✅ Boot image ready: {Path.GetFileName(bootImgPath)}");
                        UpdateStatus("✅ Boot Image Ready", System.Drawing.Color.DarkGreen);
                        patchBtn.Enabled = true;

                        // Disable Step 3 controls and mark completed
                        try {
                            factoryBtn.Invoke((Action)(() => { factoryBtn.Text = "✅ Boot Image Ready"; factoryBtn.Enabled = false; }));
                            directBootBtn.Invoke((Action)(() => { directBootBtn.Enabled = false; }));
                            openDownloadBtn.Invoke((Action)(() => { openDownloadBtn.Enabled = false; }));
                        } catch { }

                        return;
                    }
                }

                Log("❌ Could not find boot image in archive.");
                UpdateStatus("❌ Boot Image Not Found", System.Drawing.Color.DarkRed);
            } catch (Exception ex) {
                Log($"❌ Extraction error: {ex.Message}");
                UpdateStatus("❌ Extraction Failed", System.Drawing.Color.DarkRed);
            }
        }

        async Task SelectBootImageDirectly()
        {
            var dlg = new OpenFileDialog { Filter = "Boot Images|*.img" };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            bootImgPath = dlg.FileName;
            Log($"✅ Boot image selected: {Path.GetFileName(bootImgPath)}");
            UpdateStatus("✅ Boot Image Ready", System.Drawing.Color.DarkGreen);
            patchBtn.Enabled = true;
            try {
                directBootBtn.Invoke((Action)(() => { directBootBtn.Text = "✅ Boot Image Selected"; directBootBtn.Enabled = false; }));
                factoryBtn.Invoke((Action)(() => { factoryBtn.Enabled = false; }));
                openDownloadBtn.Invoke((Action)(() => { openDownloadBtn.Enabled = false; }));
            } catch { }
        }

        async Task DownloadMagiskPage()
        {
            Log("📱 Opening Magisk GitHub releases page...");
            Process.Start(new ProcessStartInfo("https://github.com/topjohnwu/Magisk/releases") { UseShellExecute = true });
            Log("👉 Download the latest Magisk APK from the releases page.");
        }

        async Task InstallMagisk()
        {
            if (!isDeviceConnected) {
                Log("❌ Device not connected. Run Step 1 first.");
                return;
            }

            var apkDlg = new OpenFileDialog { Filter = "Magisk APK|*.apk" };
            if (apkDlg.ShowDialog() != DialogResult.OK) {
                Log("⚠️ Magisk APK selection cancelled.");
                return;
            }

            try {
                Log("📱 Installing Magisk on device...");
                UpdateStatus("⏳ Installing Magisk...", System.Drawing.Color.DarkOrange);
                Run("adb", $"install -r \"{apkDlg.FileName}\"");
                await Task.Delay(2000);

                Log("✅ Magisk installed successfully!");
                UpdateStatus("✅ Magisk Installed", System.Drawing.Color.DarkGreen);
                patchBtn.Enabled = true;
                try {
                    installMagiskBtn.Invoke((Action)(() => { installMagiskBtn.Text = "✅ Magisk Installed"; installMagiskBtn.Enabled = false; }));
                    openMagiskBtn.Invoke((Action)(() => { openMagiskBtn.Enabled = false; }));
                } catch { }
            } catch (Exception ex) {
                Log($"❌ Installation error: {ex.Message}");
                UpdateStatus("❌ Installation Failed", System.Drawing.Color.DarkRed);
            }
        }

        async Task DownloadAndInstallMagisk()
        {
            if (!isDeviceConnected) {
                Log("❌ Device not connected. Run Step 1 first.");
                return;
            }

            Log("📱 Opening Magisk GitHub releases page to download APK...");
            Process.Start(new ProcessStartInfo("https://github.com/topjohnwu/Magisk/releases") { UseShellExecute = true });
            Log("👉 Download the latest Magisk APK, then select it below.");

            var apkDlg = new OpenFileDialog { Filter = "Magisk APK|*.apk" };
            if (apkDlg.ShowDialog() != DialogResult.OK) {
                Log("⚠️ Magisk APK selection cancelled.");
                return;
            }

            try {
                Log("📱 Installing Magisk on device...");
                UpdateStatus("⏳ Installing Magisk...", System.Drawing.Color.DarkOrange);
                Run("adb", $"install -r \"{apkDlg.FileName}\"");
                await Task.Delay(2000);

                Log("✅ Magisk installed successfully!");
                UpdateStatus("✅ Magisk Installed", System.Drawing.Color.DarkGreen);
                patchBtn.Enabled = true;
                try {
                    installMagiskBtn.Invoke((Action)(() => { installMagiskBtn.Text = "✅ Magisk Installed"; installMagiskBtn.Enabled = false; }));
                    openMagiskBtn.Invoke((Action)(() => { openMagiskBtn.Enabled = false; }));
                } catch { }
            } catch (Exception ex) {
                Log($"❌ Installation error: {ex.Message}");
                UpdateStatus("❌ Installation Failed", System.Drawing.Color.DarkRed);
            }
        }

        async Task PatchBootImageStep()
        {
            if (string.IsNullOrEmpty(bootImgPath)) {
                Log("❌ No boot image selected. Complete Step 3 first.");
                return;
            }

            if (!isDeviceConnected) {
                Log("❌ Device not connected. Run Step 1 first.");
                return;
            }

            try {
                Log("📤 Pushing boot image to device...");
                UpdateStatus("⏳ Pushing Image...", System.Drawing.Color.DarkOrange);
                Run("adb", $"push \"{bootImgPath}\" /sdcard/Download/original_boot.img");
                Log("✅ Image pushed!");

                Log("");
                Log("👉 NEXT ON YOUR PHONE:");
                Log("   1. Open Magisk app");
                Log("   2. Tap 'Install'");
                Log("   3. Select 'Select and Patch a File'");
                Log("   4. Pick 'original_boot.img' from Downloads");
                Log("   5. Wait for 'Patching Succeeded!' message");
                Log("   6. Return here and click 'Flash to Device'");
                Log("");

                UpdateStatus("⏳ Waiting for Magisk Patch", System.Drawing.Color.DarkOrange);
                Run("adb", "shell am start -n com.topjohnwu.magisk/.ui.MainActivity");
                flashBtn.Enabled = true;

                // Poll in background for patched image - updates status when detected
                _ = Task.Run(PollForPatchedImage);
            } catch (Exception ex) {
                Log($"❌ Error: {ex.Message}");
                UpdateStatus("❌ Push Failed", System.Drawing.Color.DarkRed);
            }
        }

        async Task PollForPatchedImage()
        {
            // Poll every 3 seconds for up to 15 minutes
            for (int i = 0; i < 300; i++) {
                await Task.Delay(3000);
                try {
                    string list = Run("adb", "shell \"ls -t /sdcard/Download/magisk_patched*.img 2>/dev/null\"");
                    string remoteFile = list?.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim())
                        .FirstOrDefault(s => s.Contains("magisk_patched"));
                    if (!string.IsNullOrEmpty(remoteFile)) {
                        Log("✅ Patched image detected! Ready to flash.");
                        UpdateStatus("✅ Magisk Patch Complete - Ready to Flash", System.Drawing.Color.DarkGreen);
                        patchBtn.Invoke((Action)(() => patchBtn.Text = "✅ Patch Complete - Ready to Flash"));
                        return;
                    }
                } catch { /* ignore polling errors */ }
            }
        }


        async Task FlashBoot()
        {
            if (!isBootloaderUnlocked) {
                Log("❌ Bootloader not unlocked. Complete Step 2 first.");
                return;
            }

            Log("⚡ Checking for patched image on device...");
            string list = Run("adb", "shell \"ls -t /sdcard/Download/magisk_patched*.img 2>/dev/null\"");
            string remoteFile = list.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();

            if (string.IsNullOrEmpty(remoteFile)) {
                Log("❌ Patched image not found. Complete the Magisk patching first.");
                return;
            }

            Log($"✅ Found: {remoteFile}");
            string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "patched_boot.img");
            Log("📥 Pulling patched image from device...");
            Run("adb", $"pull \"{remoteFile}\" \"{localPath}\"");

            Log("🔄 Rebooting to Bootloader...");
            Run("adb", "reboot bootloader");
            await Task.Delay(3000);
            
            // Wait for Fastboot
            for (int i = 0; i < 15; i++) {
                if (!string.IsNullOrWhiteSpace(Run("fastboot", "devices"))) break;
                await Task.Delay(1000);
            }

            string partition = DeviceUsesInitBoot() ? "init_boot" : "boot";
            Log($"⚡ Flashing {partition} partition (both slots)...");
            Run("fastboot", $"flash {partition}_a \"{localPath}\"");
            Run("fastboot", $"flash {partition}_b \"{localPath}\"");
            Log("✅ Flash complete! Rebooting device...");
            Run("fastboot", "reboot");
            await Task.Delay(5000);
            
            UpdateStatus("⏳ Device Rebooting", System.Drawing.Color.DarkOrange);
            Log("📱 Your device is rebooting. Wait 30 seconds then verify root.");
        }

        async Task VerifyRoot()
        {
            Log("🔍 Checking for root access...");
            if (!isDeviceConnected) {
                Log("❌ Device not connected. Connect your device first.");
                UpdateStatus("❌ No Device", System.Drawing.Color.DarkRed);
                return;
            }

            // Method 1: su -c id (standard, outputs uid=0 when root)
            string res = Run("adb", "shell \"su -c id\"");
            if (res != null && res.Contains("uid=0")) {
                Log("🚀 ROOT CONFIRMED! Your Pixel is successfully rooted!");
                UpdateStatus("🚀 ROOT SUCCESSFUL!", System.Drawing.Color.DarkGreen);
                return;
            }

            // Method 2: Magisk su 0 id -u (returns "0" when root granted)
            res = Run("adb", "shell \"su 0 id -u 2>/dev/null\"");
            if (res != null && res.Trim() == "0") {
                Log("🚀 ROOT CONFIRMED! Your Pixel is successfully rooted!");
                UpdateStatus("🚀 ROOT SUCCESSFUL!", System.Drawing.Color.DarkGreen);
                return;
            }

            // Method 3: Magisk version check (confirms Magisk daemon + root)
            res = Run("adb", "shell \"su 0 magisk -v 2>/dev/null\"");
            if (res != null && !string.IsNullOrWhiteSpace(res) && !res.Contains("not found") && !res.Contains("Permission denied") && !res.Contains("cannot")) {
                Log("🚀 ROOT CONFIRMED! Magisk is active and rooted.");
                UpdateStatus("🚀 ROOT SUCCESSFUL!", System.Drawing.Color.DarkGreen);
                return;
            }

            Log("⚠️ Root verification failed.");
            Log("💡 TIP: Open Magisk app → tap shield icon → enable 'Superuser' for Shell, then try again.");
            UpdateStatus("⚠️ Verification Failed", System.Drawing.Color.DarkOrange);
        }

        async Task OpenOtaPage()
        {
            Log("📥 Opening Google Factory Images page...");
            Process.Start(new ProcessStartInfo("https://developers.google.com/android/images") { UseShellExecute = true });
            Log("👉 Download your device's factory image ZIP file.");
        }

        // ---------------- FAILSAFE HELPERS ----------------

        bool DeviceUsesInitBoot()
        {
            string api = Run("adb", "shell getprop ro.product.first_api_level").Trim();
            if (int.TryParse(api, out int lvl) && lvl >= 33) return true;
            return (new[] { "panther", "cheetah", "lynx", "shiba", "husky" }).Contains(deviceCode);
        }

        string Run(string exe, string args)
        {
            string exePath = Path.Combine(platformToolsDir, $"{exe}.exe");
            
            // If local platform tools don't exist, try system PATH
            if (!File.Exists(exePath)) {
                exePath = $"{exe}.exe"; // Try to find in system PATH
            }

            try {
                using var p = new Process {
                    StartInfo = new ProcessStartInfo {
                        FileName = exePath, Arguments = args,
                        RedirectStandardOutput = true, RedirectStandardError = true,
                        UseShellExecute = false, CreateNoWindow = true
                    }
                };
                p.Start();
                string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit();
                return output;
            } catch { return "EXECUTION_ERROR"; }
        }
    }
}