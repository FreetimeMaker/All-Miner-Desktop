using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace All_Miner_Desktop.Services
{
    /// <summary>
    /// Ein Service zum Starten und Überwachen des XMRig-Mining-Prozesses.
    /// </summary>
    public class XmrigService
    {
        private Process? _xmrigProcess;
        private readonly string _xmrigPath;
        private readonly string _xmrigArguments;

        /// <summary>
        /// Tritt auf, wenn eine neue Zeile auf der Standardausgabe von XMRig empfangen wird.
        /// </summary>
        public event Action<string>? OutputReceived;

        /// <summary>
        /// Tritt auf, wenn eine neue Zeile auf der Standardfehlerausgabe von XMRig empfangen wird.
        /// </summary>
        public event Action<string>? ErrorReceived;

        /// <summary>
        /// Tritt auf, wenn der XMRig-Prozess beendet wird. Der Parameter ist der Exit-Code.
        /// </summary>
        public event Action<int>? ProcessExited;

        /// <summary>
        /// Gibt an, ob der XMRig-Prozess derzeit läuft.
        /// </summary>
        public bool IsRunning => _xmrigProcess != null && !_xmrigProcess.HasExited;

        /// <summary>
        /// Initialisiert eine neue Instanz des <see cref="XmrigService"/> Klasse.
        /// </summary>
        /// <param name="xmrigPath">Der vollständige Pfad zur XMRig-Ausführungsdatei.</param>
        /// <param name="xmrigArguments">Die Befehlszeilenargumente, die an XMRig übergeben werden sollen.</param>
        /// <exception cref="ArgumentNullException">Wird ausgelöst, wenn <paramref name="xmrigPath"/> oder <paramref name="xmrigArguments"/> null ist.</exception>
        /// <exception cref="FileNotFoundException">Wird ausgelöst, wenn die XMRig-Ausführungsdatei unter dem angegebenen Pfad nicht gefunden wird.</exception>
        public XmrigService(string xmrigPath, string xmrigArguments)
        {
            _xmrigPath = xmrigPath ?? throw new ArgumentNullException(nameof(xmrigPath));
            _xmrigArguments = xmrigArguments ?? throw new ArgumentNullException(nameof(xmrigArguments));

            if (!File.Exists(_xmrigPath))
            {
                throw new FileNotFoundException($"XMRig-Ausführungsdatei nicht gefunden unter: {_xmrigPath}");
            }
        }

        /// <summary>
        /// Startet den XMRig-Mining-Prozess.
        /// </summary>
        public void StartMiner()
        {
            if (IsRunning)
            {
                OutputReceived?.Invoke("XMRig läuft bereits.");
                return;
            }

            _xmrigProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = _xmrigPath,
                    Arguments = _xmrigArguments,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false, // Wichtig, um die Ausgabe umzuleiten
                    CreateNoWindow = true,   // Erstellt kein separates Konsolenfenster
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                },
                EnableRaisingEvents = true // Wichtig für das Process.Exited-Ereignis
            };

            _xmrigProcess.OutputDataReceived += (sender, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    OutputReceived?.Invoke(e.Data);
                }
            };

            _xmrigProcess.ErrorDataReceived += (sender, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    ErrorReceived?.Invoke(e.Data);
                }
            };

            _xmrigProcess.Exited += (sender, e) =>
            {
                int exitCode = _xmrigProcess.ExitCode;
                OutputReceived?.Invoke($"XMRig-Prozess beendet mit Code: {exitCode}");
                ProcessExited?.Invoke(exitCode);
                _xmrigProcess.Dispose(); // Prozessobjekt bereinigen
                _xmrigProcess = null;    // Referenz löschen
            };

            try
            {
                _xmrigProcess.Start();
                _xmrigProcess.BeginOutputReadLine(); // Beginnt das asynchrone Lesen der Standardausgabe
                _xmrigProcess.BeginErrorReadLine();  // Beginnt das asynchrone Lesen der Standardfehlerausgabe
                OutputReceived?.Invoke($"XMRig gestartet mit Argumenten: {_xmrigArguments}");
            }
            catch (Exception ex)
            {
                ErrorReceived?.Invoke($"Fehler beim Starten von XMRig: {ex.Message}");
                _xmrigProcess?.Dispose();
                _xmrigProcess = null;
            }
        }

        /// <summary>
        /// Stoppt den XMRig-Mining-Prozess.
        /// </summary>
        public void StopMiner()
        {
            if (!IsRunning)
            {
                OutputReceived?.Invoke("XMRig läuft nicht.");
                return;
            }

            try
            {
                // Versucht, den Prozess sanft zu beenden (sendet SIGTERM auf Linux)
                _xmrigProcess?.Kill(true); // true, um auch Kindprozesse zu beenden
                _xmrigProcess?.WaitForExit(5000); // Wartet bis zu 5 Sekunden auf das Beenden

                if (IsRunning)
                {
                    ErrorReceived?.Invoke("XMRig-Prozess wurde nicht ordnungsgemäß beendet. Erzwinge das Beenden.");
                    _xmrigProcess?.Kill(); // Erzwingt das Beenden, falls es nicht von selbst beendet wurde
                }
                OutputReceived?.Invoke("XMRig-Prozess gestoppt.");
            }
            catch (Exception ex)
            {
                ErrorReceived?.Invoke($"Fehler beim Stoppen von XMRig: {ex.Message}");
            }
            finally
            {
                _xmrigProcess?.Dispose();
                _xmrigProcess = null;
            }
        }
    }
}