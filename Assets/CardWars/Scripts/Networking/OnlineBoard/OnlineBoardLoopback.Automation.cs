#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;

namespace CardWars.OnlineBoard
{
    public sealed partial class OnlineBoardLoopback
    {
        private string automationCase;
        private float automationUntil, automationReadyAt;
        private bool automationDone;

        private void StartAutomation()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-cw-board-test");
            if (i < 0) return;
            Application.runInBackground = true;
            if (i + 3 >= args.Length || (args[i + 1] != "host" && args[i + 1] != "client") ||
                !ushort.TryParse(args[i + 3], out ushort port) || !Guid.TryParseExact(Environment.GetEnvironmentVariable("CW_BOARD_PROOF"), "N", out var proof))
            { TestExit(false, "Invalid test arguments"); return; }

            bool asHost = args[i + 1] == "host";
            automationCase = args[i + 2];
            if (automationCase != "probes" && automationCase != "cut" && automationCase != "invalid" && automationCase != "version" && automationCase != "reverse")
            { TestExit(false, "Unknown test case"); return; }
            automationUntil = Time.realtimeSinceStartup + 24;
            IBoardAdmissionVerifier fixture = null;
            if (asHost)
            {
                if (!Guid.TryParseExact(Environment.GetEnvironmentVariable("CW_BOARD_GUEST"), "N", out var guest) || guest == proof)
                { TestExit(false, "Invalid host fixture parameters"); return; }
                fixture = automationCase == "reverse" ? new LoopbackBoardFixture(proof, guest) : new LoopbackBoardFixture(guest, proof);
            }
            else
            {
                readyDelay = automationCase == "probes" || automationCase == "cut" ? 3 : 0;
                if (automationCase == "version") clientCompatibility++;
            }
            if (!StartPeer(asHost, port, proof, fixture)) TestExit(false, "Could not start test peer");
        }

        private void PollAutomation()
        {
            if (automationCase == null || automationDone) return;
            if (Time.realtimeSinceStartup > automationUntil) { TestExit(false, "Test timed out"); return; }
            switch (automationCase)
            {
                case "probes":
                case "reverse":
                    if (!ready) return;
                    if (automationReadyAt == 0) automationReadyAt = Time.realtimeSinceStartup + 0.6f;
                    if (Time.realtimeSinceStartup < automationReadyAt) return;
                    BoardSeat expected = host == (automationCase == "reverse") ? BoardSeat.One : BoardSeat.Two;
                    TestExit(totalReady == 1 && SingleManager() && (BoardSeat)offer.Seat == expected, "Ready once with expected perspective");
                    break;
                case "cut":
                    if (!host && viewConfigured && !ackSent && !cleanup && manager.IsListening)
                        QueueAbort("Test cut before readiness");
                    if (!manager.IsListening && !cleanup && viewConfigured)
                        TestExit(totalReady == 0 && SingleManager() && !UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BoardPath).IsValid(), "Cut before readiness; board unloaded");
                    break;
                case "invalid":
                case "version":
                    if (!host && !manager.IsListening && !cleanup)
                        TestExit(totalReady == 0 && !loadIssued && status == (automationCase == "version" ? "Incompatible board protocol" : "Invalid actor or unavailable seat"), "Connection rejected before load");
                    break;
            }
        }

        private void TestExit(bool pass, string description)
        {
            automationDone = true;
            Trace($"TEST {(pass ? "PASS" : "FAIL")}: {description}");
            Application.Quit(pass ? 0 : 2);
        }
    }
}
#endif
