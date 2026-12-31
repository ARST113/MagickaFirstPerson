// In-process Magicka 1.10.4.2 semantic API. Pipe threads only validate/enqueue;
// every game read, reflection call and action is performed by Pump on the
// native game thread (the existing BeforeInput/AfterInput IL hook).
using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Magicka;
using Magicka.GameLogic;
using Magicka.GameLogic.Entities;
using Magicka.GameLogic.GameStates;
using Magicka.Levels;
using Microsoft.Xna.Framework;
using PolygonHead;
using Game = Magicka.Game;

namespace MagickaFirstPerson
{
    internal sealed class SemanticBridge
    {
        private const int MaxQueue = 256;
        private const int EventCapacity = 256;
        private const int MaxWaiters = 8;
        private const int RequestTimeoutMilliseconds = 10000;
        private const int NativeSpellQueueCapacity = 5;
        private const string HandshakeName = "MagickaFirstPerson.semantic.json";
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private static readonly SemanticBridge Instance = new SemanticBridge();
        private readonly object sync = new object();
        private readonly Queue requests = new Queue();
        private readonly Queue events = new Queue();
        private string token;
        private string pipeName;
        private string executable;
        private DateTime startedUtc;
        private int processId;
        private float forward;
        private float strafe;
        private float yawDelta;
        private float pitchDelta;
        private bool jumpRequested;
        private bool stopping;
        private bool movementActive;
        private int moveUntilTick;
        private Thread listener;
        private NamedPipeServerStream activePipe;
        private bool stoppingListener;
        private bool modStateKnown;
        private bool lastEnabled;
        private bool lastHandsEnabled;
        private bool sceneKnown;
        private string lastSceneKey;

        private SemanticBridge() { }

        internal static void Start()
        {
            Instance.StartOnce();
        }

        private void StartOnce()
        {
            lock (sync)
            {
                if (listener != null) return;
                try
                {
                    token = NewToken();
                    using (Process process = Process.GetCurrentProcess())
                    {
                        processId = process.Id;
                        executable = process.MainModule.FileName;
                        startedUtc = process.StartTime.ToUniversalTime();
                    }
                    pipeName = "MagickaFirstPerson.semantic." + processId.ToString(CultureInfo.InvariantCulture) + "." +
                        Path.GetRandomFileName().Replace('.', '_');
                    modStateKnown = true;
                    lastEnabled = RuntimeHooks.SemanticEnabled;
                    lastHandsEnabled = RuntimeHooks.SemanticHandsEnabled;
                    WriteHandshake();
                    AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
                    AppDomain.CurrentDomain.DomainUnload += OnProcessExit;
                    listener = new Thread(Listen);
                    listener.IsBackground = true;
                    listener.Name = "Magicka semantic protocol";
                    listener.Start();
                }
                catch (Exception error)
                {
                    RecordError("bridge.start", error);
                    try { DeleteHandshake(); } catch { }
                    listener = null;
                }
            }
        }

        private static string NewToken()
        {
            byte[] bytes = new byte[32];
            new RNGCryptoServiceProvider().GetBytes(bytes);
            StringBuilder hex = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return hex.ToString();
        }

        private void Listen()
        {
            while (true)
            {
                lock (sync) { if (stoppingListener) return; }
                NamedPipeServerStream pipe = null;
                try
                {
                    pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, MaxWaiters,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    lock (sync)
                    {
                        if (stoppingListener) return;
                        activePipe = pipe;
                    }
                    pipe.WaitForConnection();
                    // The listener owns the pipe until this synchronous client
                    // completes. Returning before HandleClient would dispose a
                    // live channel; MaxWaiters=8 is the connection backlog.
                    HandleClient(pipe);
                }
                catch (Exception error)
                {
                    lock (sync) { if (stoppingListener) return; }
                    if (!(error is IOException) && !(error is ObjectDisposedException))
                        RecordError("bridge.listener", error);
                    // Avoid a hot failure loop without putting any sleep in the
                    // game update path. Broken/disconnected clients are normal.
                    Thread.Sleep(25);
                }
                finally
                {
                    lock (sync)
                    {
                        if (Object.ReferenceEquals(activePipe, pipe)) activePipe = null;
                    }
                    if (pipe != null) { try { pipe.Dispose(); } catch { } }
                }
            }
        }

        private void HandleClient(NamedPipeServerStream pipe)
        {
            try
            {
                using (MemoryStream buffer = new MemoryStream(4096))
                {
                    byte[] chunk = new byte[8192];
                    int lineFeed = -1;
                    long requestDeadline = Stopwatch.GetTimestamp() +
                        (long)RequestTimeoutMilliseconds * Stopwatch.Frequency / 1000;
                    while (true)
                    {
                        long remainingTicks = requestDeadline - Stopwatch.GetTimestamp();
                        if (remainingTicks <= 0)
                        {
                            WriteError(pipe, null, "timeout", "Request exceeded 10 seconds");
                            return;
                        }
                        int remainingMs = (int)Math.Min(RequestTimeoutMilliseconds,
                            remainingTicks * 1000 / Stopwatch.Frequency);
                        IAsyncResult readResult = pipe.BeginRead(chunk, 0, chunk.Length, null, null);
                        if (!readResult.AsyncWaitHandle.WaitOne(remainingMs))
                        {
                            WriteError(pipe, null, "timeout", "Request exceeded 10 seconds");
                            return;
                        }
                        int count = pipe.EndRead(readResult);
                        if (count == 0)
                        {
                            if (buffer.Length == 0) return;
                            // A request without its required newline is invalid,
                            // not EOF-terminated JSON.
                            WriteError(pipe, null, "invalid_request", "Request newline is required");
                            return;
                        }
                        buffer.Write(chunk, 0, count);
                        if (buffer.Length > SemanticProtocol.MaxMessageBytes)
                        {
                            WriteError(pipe, null, "request_too_large", "Request exceeds 1 MiB");
                            return;
                        }
                        byte[] bytes = buffer.GetBuffer();
                        for (int i = 0; i < count; ++i)
                            if (bytes[(int)buffer.Length - count + i] == 10) { lineFeed = (int)buffer.Length - count + i; break; }
                        if (lineFeed >= 0)
                        {
                            byte[] line = new byte[lineFeed];
                            Array.Copy(bytes, line, lineFeed);
                            string text;
                            try { text = StrictUtf8.GetString(line); }
                            catch (DecoderFallbackException) { WriteError(pipe, null, "invalid_utf8", "Request is not strict UTF-8"); return; }
                            Hashtable request;
                            try { request = SemanticProtocol.Parse(text) as Hashtable; }
                            catch (Exception parseError) { WriteError(pipe, null, "invalid_json", parseError.Message); return; }
                            if (request == null) { WriteError(pipe, null, "invalid_request", "Request must be an object"); return; }
                            if (!HasOnlyFields(request, "protocol", "id", "token", "method", "params"))
                            { WriteError(pipe, requestID(request), "invalid_request", "Unknown request field"); return; }
                            if (!ValidId(request["id"])) { WriteError(pipe, requestID(request), "invalid_request", "id must be an integer or string"); return; }
                            if (!ValidProtocol(request["protocol"])) { WriteError(pipe, requestID(request), "invalid_protocol", "Unsupported protocol"); return; }
                            string suppliedToken = request["token"] as string;
                            if (string.IsNullOrEmpty(suppliedToken) || !EqualToken(suppliedToken, token))
                            { WriteError(pipe, requestID(request), "unauthorized", "Invalid token"); return; }
                            object method = request["method"];
                            if (!(method is string) || !((string)method == "state" || (string)method == "events" || (string)method == "action"))
                            { WriteError(pipe, requestID(request), "invalid_method", "Expected state, events or action"); return; }
                            object parameters = request["params"];
                            if (parameters != null && !(parameters is Hashtable))
                            { WriteError(pipe, requestID(request), "invalid_request", "params must be an object"); return; }
                            Request pending = new Request(requestID(request), (string)method,
                                parameters as Hashtable, Stopwatch.GetTimestamp());
                            if (!Enqueue(pending))
                            { WriteError(pipe, pending.ID, "busy", "Game request queue is full"); return; }
                            Response response = WaitResponse(pending);
                            WriteResponse(pipe, response);
                            return; // one newline-delimited request per connection
                        }
                    }
                }
            }
            catch (IOException) { /* peer disconnected while a game request was pending */ }
            catch (ObjectDisposedException) { }
            catch (Exception error) { RecordError("bridge.client", error); }
            // Listen.finally is the sole pipe owner and disposes the channel.
        }

        private static object requestID(Hashtable request)
        {
            object id = request == null ? null : request["id"];
            return ValidId(id) ? id : null;
        }

        private static bool ValidId(object id)
        {
            if (id == null) return false;
            if (id is long)
            {
                long n = (long)id;
                return n >= Int32.MinValue && n <= Int32.MaxValue;
            }
            if (id is string) return ((string)id).Length > 0 && ((string)id).Length <= 128;
            return false;
        }

        private static bool ValidProtocol(object protocol)
        {
            return protocol is long && (long)protocol == SemanticProtocol.Protocol;
        }

        private bool EqualToken(string supplied, string expected)
        {
            if (supplied == null || expected == null || supplied.Length != expected.Length) return false;
            int difference = 0;
            for (int i = 0; i < supplied.Length; ++i) difference |= supplied[i] ^ expected[i];
            return difference == 0;
        }

        private static bool HasOnlyFields(Hashtable value, params string[] allowed)
        {
            if (value == null) return false;
            foreach (DictionaryEntry entry in value)
            {
                string name = entry.Key as string;
                if (name == null || !ContainsName(allowed, name)) return false;
            }
            return true;
        }

        private static bool ContainsName(string[] names, string selected)
        {
            foreach (string name in names)
                if (string.Equals(name, selected, StringComparison.Ordinal)) return true;
            return false;
        }

        private static void RequireFields(Hashtable value, params string[] required)
        {
            if (value == null) throw new SemanticException("invalid_params", "params must be an object");
            if (!HasOnlyFields(value, required))
                throw new SemanticException("invalid_params", "Unknown params field");
            foreach (string name in required)
                if (!value.ContainsKey(name))
                    throw new SemanticException("invalid_params", "Missing params field: " + name);
        }

        private static void RequireAllowedFields(Hashtable value, params string[] allowed)
        {
            if (value == null) throw new SemanticException("invalid_params", "params must be an object");
            if (!HasOnlyFields(value, allowed))
                throw new SemanticException("invalid_params", "Unknown params field");
        }

        private static void RequireEmptyParams(Hashtable value)
        {
            if (value == null) return;
            if (value.Count != 0)
                throw new SemanticException("invalid_params", "This method accepts no params fields");
        }

        private bool Enqueue(Request request)
        {
            lock (sync)
            {
                if (requests.Count >= MaxQueue) return false;
                requests.Enqueue(request);
                return true;
            }
        }

        private Response WaitResponse(Request request)
        {
            lock (sync)
            {
                while (!request.Done)
                {
                    if (stoppingListener)
                    {
                        request.TimedOut = true;
                        return Error(request.ID, "shutdown", "Game process is exiting");
                    }
                    long elapsedMs = (Stopwatch.GetTimestamp() - request.StartedTicks) * 1000 / Stopwatch.Frequency;
                    long remaining = RequestTimeoutMilliseconds - elapsedMs;
                    if (remaining <= 0)
                    {
                        request.TimedOut = true;
                        return Error(request.ID, "timeout", "Game thread exceeded 10 seconds");
                    }
                    Monitor.Wait(sync, (int)Math.Min(remaining, 250));
                }
                return request.Response;
            }
        }

        private static void WriteError(NamedPipeServerStream pipe, object id, string code, string message)
        {
            WriteResponse(pipe, Error(id, code, message));
        }

        private static void WriteResponse(NamedPipeServerStream pipe, Response response)
        {
            Hashtable envelope = Envelope(response.ID, response.Ok, response.Result, response.Code, response.Message);
            byte[] bytes = SemanticProtocol.ResponseBytes(SemanticProtocol.Serialize(envelope));
            pipe.Write(bytes, 0, bytes.Length);
            pipe.Flush();
        }

        private static Hashtable Envelope(object id, bool ok, object result, string code, string message)
        {
            Hashtable root = new Hashtable(StringComparer.Ordinal);
            root["protocol"] = SemanticProtocol.Protocol;
            root["id"] = id;
            root["ok"] = ok;
            if (ok) root["result"] = result;
            else
            {
                Hashtable error = new Hashtable(StringComparer.Ordinal);
                error["code"] = code ?? "internal_error";
                error["message"] = message ?? "Unknown error";
                root["error"] = error;
            }
            return root;
        }

        private static Response Error(object id, string code, string message)
        {
            return new Response(id, false, null, code, message);
        }

        private sealed class Request
        {
            internal readonly object ID;
            internal readonly string Method;
            internal readonly Hashtable Params;
            internal readonly long StartedTicks;
            internal bool Done;
            internal bool TimedOut;
            internal Response Response;
            internal Request(object id, string method, Hashtable parameters, long startedTicks)
            {
                ID = id; Method = method; Params = parameters; StartedTicks = startedTicks;
            }
        }

        private sealed class Response
        {
            internal readonly object ID;
            internal readonly bool Ok;
            internal readonly object Result;
            internal readonly string Code;
            internal readonly string Message;
            internal Response(object id, bool ok, object result, string code, string message)
            { ID = id; Ok = ok; Result = result; Code = code; Message = message; }
        }

        // ---- Game-thread boundary -------------------------------------------------

        internal static void Pump()
        {
            Instance.PumpGameThread();
        }

        private void PumpGameThread()
        {
            try
            {
                for (;;)
                {
                    Request request;
                    lock (sync)
                    {
                        if (requests.Count == 0) return;
                        request = (Request)requests.Dequeue();
                    }
                    // A disconnected/timed-out client must not cause a stale
                    // gameplay action to run when the native pump resumes.
                    if (request.TimedOut) continue;
                    Response response;
                    string action = request.Method == "action" ? RequestedAction(request.Params) : null;
                    try
                    {
                        if (request.Method == "state")
                        {
                            RequireEmptyParams(request.Params);
                            response = Success(request.ID, BuildState());
                        }
                        else if (request.Method == "events") response = Success(request.ID, BuildEvents(request.Params));
                        else response = ExecuteAction(request.ID, request.Params);
                        if (request.Method == "action")
                            RecordGameplayEvent("action_accepted", action, response.Result);
                    }
                    catch (SemanticException error)
                    {
                        RecordError("game.request", error);
                        if (request.Method == "action")
                        {
                            Hashtable rejection = new Hashtable(StringComparer.Ordinal);
                            rejection["code"] = error.Code;
                            rejection["message"] = error.Message;
                            RecordGameplayEvent("action_rejected", action, rejection);
                        }
                        // Preserve the agent's structured refusal code instead of
                        // flattening every SemanticException to game_error.
                        response = Error(request.ID, error.Code, SafeMessage(error));
                    }
                    catch (Exception error)
                    {
                        RecordError("game.request", error);
                        if (request.Method == "action")
                        {
                            Hashtable rejection = new Hashtable(StringComparer.Ordinal);
                            rejection["code"] = "game_error";
                            rejection["message"] = SafeMessage(error);
                            RecordGameplayEvent("action_rejected", action, rejection);
                        }
                        response = Error(request.ID, "game_error", SafeMessage(error));
                    }
                    lock (sync)
                    {
                        if (!request.TimedOut) { request.Response = response; request.Done = true; }
                        Monitor.PulseAll(sync);
                    }
                }
            }
            catch (Exception error) { RecordError("game.pump", error); }
        }

        private static Response Success(object id, object result)
        {
            return new Response(id, true, result, null, null);
        }

        private Response ExecuteAction(object id, Hashtable parameters)
        {
            if (parameters == null) throw new SemanticException("invalid_params", "params object is required");
            string method = StringValue(parameters, "type", null);
            if (method == null) throw new SemanticException("invalid_params", "type is required");
            ValidateActionParameters(parameters, method);
            bool gameplay = method == "move" || method == "look" || method == "jump" ||
                method == "conjure" || method == "cast_spell" || method == "combat_button" ||
                method == "interact" || method == "load_scene";
            if ((method == "move" || method == "look" || method == "jump") &&
                (!RuntimeHooks.SemanticEnabled || !RuntimeHooks.SemanticRemapped))
                throw new SemanticException("gameplay_unavailable", "First-person semantic input is not active");
            GameContext context = gameplay ? RequireGameplay() : null;
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["type"] = method;
            switch (method)
            {
                case "move":
                    float forward = RequiredNumber(parameters, "forward", -1f, 1f);
                    float strafe = RequiredNumber(parameters, "strafe", -1f, 1f);
                    int duration = RequiredInt(parameters, "duration_ms", 1, 10000);
                    this.forward = Math.Abs(forward) < 0.0001f ? 0f : forward;
                    this.strafe = Math.Abs(strafe) < 0.0001f ? 0f : strafe;
                    bool moving = this.forward != 0f || this.strafe != 0f;
                    if (moving && !movementActive)
                        RecordGameplayEvent("movement_start", method, MovementEventValue(duration));
                    else if (!moving && movementActive)
                        RecordGameplayEvent("movement_stop", method, MovementEventValue(0));
                    movementActive = moving;
                    moveUntilTick = moving ? unchecked(Environment.TickCount + duration) : 0;
                    stopping = false;
                    result["forward"] = this.forward;
                    result["strafe"] = this.strafe;
                    result["duration_ms"] = duration;
                    result["active"] = moving;
                    break;
                case "stop_move":
                    this.forward = this.strafe = 0f;
                    moveUntilTick = 0;
                    stopping = true;
                    movementActive = false;
                    result["stopped"] = true;
                    RecordGameplayEvent("movement_stop", method, result);
                    break;
                case "look":
                    yawDelta += RequiredNumber(parameters, "yaw_delta_degrees", -360f, 360f);
                    pitchDelta += RequiredNumber(parameters, "pitch_delta_degrees", -89f, 89f);
                    result["queued"] = true;
                    break;
                case "jump":
                    jumpRequested = true;
                    result["queued"] = true;
                    break;
                case "load_scene":
                    result = LoadSceneAction(parameters, context);
                    result["type"] = method;
                    break;
                case "startup_continue":
                    result = StartupContinueAction();
                    result["type"] = method;
                    break;
                case "menu_input":
                    result = MenuInputAction(parameters);
                    result["type"] = method;
                    break;
                case "conjure":
                    string element = RequiredChoice(parameters, "element",
                        "earth", "water", "cold", "fire", "lightning", "arcane", "life", "shield");
                    Hashtable conjure = ConjureNative(context.Avatar, element);
                    result["element"] = element;
                    result["queue_before"] = conjure["queue_before"];
                    result["queue_after"] = conjure["queue_after"];
                    result["queue_count"] = conjure["queue_after"];
                    result["queue_changed"] = conjure["queue_changed"];
                    result["chanted_delta"] = conjure["chanted_delta"];
                    result["fingerprint_before"] = conjure["fingerprint_before"];
                    result["fingerprint_after"] = conjure["fingerprint_after"];
                    result["can_cast_before"] = conjure["can_cast_before"];
                    result["cooldown_applied"] = conjure["cooldown_applied"];
                    result["native_evidence"] = conjure["native_evidence"];
                    result["accepted"] = true;
                    break;
                case "cast_spell":
                    result = CastSpellAction(parameters, context);
                    result["type"] = method;
                    break;
                case "combat_button":
                    string button = RequiredChoice(parameters, "button", "attack", "force", "area", "self", "magick");
                    bool pressed = RequiredBool(parameters, "pressed");
                    Hashtable combat = CombatButton(button, pressed, context);
                    result = combat;
                    result["type"] = method;
                    break;
                case "interact":
                    context.Avatar.Interact();
                    result["accepted"] = true;
                    break;
                case "dialog_input":
                    result = DialogInputAction(parameters);
                    result["type"] = method;
                    break;
                case "pause_input":
                    result = PauseInputAction(parameters);
                    result["type"] = method;
                    break;
                case "skip_cutscene":
                    result = SkipCutsceneAction();
                    result["type"] = method;
                    break;
                case "set_hands":
                    RuntimeHooks.SetSemanticHands(RequiredBool(parameters, "enabled"));
                    result["enabled"] = RuntimeHooks.SemanticHandsEnabled;
                    break;
                case "set_enabled":
                    RuntimeHooks.SetSemanticEnabled(RequiredBool(parameters, "enabled"));
                    result["enabled"] = RuntimeHooks.SemanticEnabled;
                    break;
                case "render_probe":
                    bool probeWasPending = RuntimeHooks.SemanticRenderProbePending;
                    int renderProbeId = RuntimeHooks.RequestSemanticRenderProbe();
                    result["probe_id"] = renderProbeId;
                    result["queued"] = !probeWasPending;
                    result["pending"] = RuntimeHooks.SemanticRenderProbePending;
                    result["phase"] = "before_present";
                    break;
                default:
                    throw new SemanticException("invalid_action", "Unknown action: " + method);
            }
            return Success(id, result);
        }

        private static void ValidateActionParameters(Hashtable parameters, string method)
        {
            switch (method)
            {
                case "move":
                    RequireFields(parameters, "type", "forward", "strafe", "duration_ms");
                    RequiredNumber(parameters, "forward", -1f, 1f);
                    RequiredNumber(parameters, "strafe", -1f, 1f);
                    RequiredInt(parameters, "duration_ms", 1, 10000);
                    break;
                case "stop_move":
                case "jump":
                case "startup_continue":
                case "interact":
                    RequireFields(parameters, "type");
                    break;
                case "load_scene":
                    RequireFields(parameters, "type", "scene", "area");
                    RequiredSemanticName(parameters, "scene");
                    RequiredSemanticName(parameters, "area");
                    break;
                case "look":
                    RequireFields(parameters, "type", "yaw_delta_degrees", "pitch_delta_degrees");
                    RequiredNumber(parameters, "yaw_delta_degrees", -360f, 360f);
                    RequiredNumber(parameters, "pitch_delta_degrees", -89f, 89f);
                    break;
                case "menu_input":
                    RequireFields(parameters, "type", "direction");
                    RequiredChoice(parameters, "direction", "up", "down", "left", "right", "confirm", "back");
                    break;
                case "conjure":
                    RequireFields(parameters, "type", "element");
                    RequiredChoice(parameters, "element",
                        "earth", "water", "cold", "fire", "lightning", "arcane", "life", "shield");
                    break;
                case "cast_spell":
                    RequireFields(parameters, "type", "elements", "mode");
                    RequiredChoice(parameters, "mode", "normal", "force", "area", "self", "magick", "weapon");
                    RequiredElements(parameters);
                    break;
                case "combat_button":
                    RequireFields(parameters, "type", "button", "pressed");
                    RequiredChoice(parameters, "button", "attack", "force", "area", "self", "magick");
                    RequiredBool(parameters, "pressed");
                    break;
                case "dialog_input":
                    RequireFields(parameters, "type", "direction");
                    RequiredChoice(parameters, "direction", "up", "down", "left", "right", "confirm", "back");
                    break;
                case "pause_input":
                    RequireFields(parameters, "type", "direction");
                    RequiredChoice(parameters, "direction", "toggle", "select", "back", "up", "down", "left", "right");
                    break;
                case "skip_cutscene":
                case "render_probe":
                    RequireFields(parameters, "type");
                    break;
                case "set_hands":
                case "set_enabled":
                    RequireFields(parameters, "type", "enabled");
                    RequiredBool(parameters, "enabled");
                    break;
                default:
                    throw new SemanticException("invalid_action", "Unknown action: " + method);
            }
        }

        private Hashtable CastSpellAction(Hashtable parameters, GameContext context)
        {
            string mode = RequiredChoice(parameters, "mode", "normal", "force", "area", "self", "magick", "weapon");
            string[] elements = RequiredElements(parameters);
            int queueBefore = QueueCount(context.Avatar);
            ArrayList conjureSteps = new ArrayList(elements.Length);
            // Conjure<Element> is the native route: each method calls
            // Avatar.HandleCombo in its authored order. Never synthesize a
            // Spell, CastType or ControllerDirection and never call CastSpell.
            for (int i = 0; i < elements.Length; ++i)
                conjureSteps.Add(ConjureNative(context.Avatar, elements[i]));
            int queueAfterConjure = QueueCount(context.Avatar);
            string nativeMode = mode == "normal" ? "weapon" : mode;

            Hashtable combat = CombatButton(nativeMode == "weapon" ? "attack" : nativeMode, true, context);
            bool pressed = (bool)combat["accepted"];
            if (!pressed)
                throw new SemanticException("action_rejected", "Native " + mode +
                    " action did not engage (staff/equipment/tutorial/input state)");
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["mode"] = mode;
            result["native_cast_type"] = nativeMode;
            result["elements"] = elements;
            result["queue_before"] = queueBefore;
            result["queue_after_conjure"] = queueAfterConjure;
            result["queue_after"] = QueueCount(context.Avatar);
            result["queue_count"] = QueueCount(context.Avatar);
            result["conjure_steps"] = conjureSteps;
            result["combat_evidence"] = combat;
            result["pressed"] = true;
            // Attack/Force/Area/Self are native held cast buttons. The bridge
            // never releases them implicitly; combat_button(pressed=false) does.
            result["release_required"] = nativeMode != "magick";
            return result;
        }

        private static Hashtable ConjureNative(Avatar avatar, string element)
        {
            object polymorphed = Read(avatar, "Polymorphed");
            if (polymorphed is bool && (bool)polymorphed)
                throw new SemanticException("action_rejected", "Native avatar is polymorphed and cannot conjure");
            object controller = Read(Player.Local, "Controller");
            object elements = controller == null ? null : Read(controller, "mElements");
            if (elements == null)
                throw new SemanticException("action_rejected", "Native ElementManager is unavailable");
            Type elementType = NativeType("Magicka.Elements");
            object nativeElement = Enum.Parse(elementType, Capitalize(element), true);
            bool canCast = (bool)InvokeNative(elements, "CanCast", nativeElement);
            int queueBefore = QueueCount(avatar);
            int chantedBefore = NativeIntMember(avatar, "mChantedSpells", -1);
            string fingerprintBefore = QueueFingerprint(avatar.SpellQueue);
            if (!canCast)
                throw new SemanticException("action_rejected", "Native ElementManager cannot cast " + element);
            InvokeNative(avatar, "Conjure" + Capitalize(element));
            InvokeNative(elements, "Cooldown", nativeElement);
            int queueAfter = QueueCount(avatar);
            int chantedAfter = NativeIntMember(avatar, "mChantedSpells", -1);
            string fingerprintAfter = QueueFingerprint(avatar.SpellQueue);
            bool queueChanged = fingerprintBefore != null && fingerprintAfter != null &&
                !string.Equals(fingerprintBefore, fingerprintAfter, StringComparison.Ordinal);
            int chantedDelta = chantedBefore < 0 || chantedAfter < 0 ? 0 : chantedAfter - chantedBefore;
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["element"] = element;
            result["queue_before"] = queueBefore;
            result["queue_after"] = queueAfter;
            result["queue_changed"] = queueChanged;
            result["fingerprint_before"] = fingerprintBefore;
            result["fingerprint_after"] = fingerprintAfter;
            result["chanted_delta"] = chantedDelta;
            result["can_cast_before"] = canCast;
            result["cooldown_applied"] = true;
            result["native_evidence"] = chantedDelta > 0 && queueChanged
                ? "Avatar.mChantedSpells increased and the full SpellQueue fingerprint changed"
                : "No retained native spell evidence";
            if (chantedDelta <= 0 || !queueChanged)
                throw new SemanticException("action_not_applied", "Native conjure was not retained (opposites, combination, tutorial or queue limit)");
            return result;
        }

        private static int NativeIntMember(object target, string name, int fallback)
        {
            object value = Read(target, name);
            return value is int ? (int)value : fallback;
        }

        private static bool NativeBoolMember(object target, string name, bool fallback)
        {
            object value = Read(target, name);
            return value is bool ? (bool)value : fallback;
        }

        private static string QueueFingerprint(object queue)
        {
            IEnumerable sequence = queue as IEnumerable;
            if (sequence == null) return null;
            StringBuilder value = new StringBuilder();
            string[] magnitudes = new string[] {
                "EarthMagnitude", "WaterMagnitude", "ColdMagnitude", "FireMagnitude",
                "LightningMagnitude", "ArcaneMagnitude", "LifeMagnitude", "ShieldMagnitude",
                "IceMagnitude", "SteamMagnitude", "PoisonMagnitude"
            };
            foreach (object spell in sequence)
            {
                object element = Read(spell, "Element");
                MethodInfo getType = spell.GetType().GetMethod("GetSpellType",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (element == null || !(element is Enum) || getType == null) return null;
                object spellType = getType.Invoke(spell, null);
                int elementValue = Convert.ToInt32(element, CultureInfo.InvariantCulture);
                int typeValue = Convert.ToInt32(spellType, CultureInfo.InvariantCulture);
                value.Append(elementValue).Append(':').Append(typeValue);
                for (int i = 0; i < magnitudes.Length; ++i)
                {
                    object magnitude = Read(spell, magnitudes[i]);
                    if (!(magnitude is int)) return null;
                    value.Append(':').Append((int)magnitude);
                }
                value.Append('|');
            }
            return value.ToString();
        }

        private Hashtable CombatButton(string button, bool pressed, GameContext context)
        {
            object avatar = context.Avatar;
            Hashtable before = button == "magick" ? BoostEvidence(avatar) : CombatEvidence(avatar);
            bool castEngaged = false;
            bool meleeEngaged = false;
            bool boostEngaged = false;
            if (!pressed)
            {
                switch (button)
                {
                    case "attack": InvokeNative(avatar, "AttackRelease"); break;
                    case "force": InvokeNative(avatar, "ForceReleased"); break;
                    case "area": InvokeNative(avatar, "AreaReleased"); break;
                    case "self": InvokeNative(avatar, "SpecialRelease"); break;
                    case "magick": break;
                }
            }
            else
            {
                switch (button)
                {
                    case "attack":
                        bool castBefore = CastButton(avatar, "Weapon");
                        InvokeNative(avatar, "Attack");
                        castEngaged = !castBefore && CastButton(avatar, "Weapon");
                        break;
                    case "force":
                        bool forceBefore = CastButton(avatar, "Force");
                        InvokeNative(avatar, "ForcePressed");
                        castEngaged = !forceBefore && CastButton(avatar, "Force");
                        break;
                    case "area":
                        bool areaBefore = CastButton(avatar, "Area");
                        InvokeNative(avatar, "AreaPressed");
                        castEngaged = !areaBefore && CastButton(avatar, "Area");
                        break;
                    case "self":
                        bool selfBefore = CastButton(avatar, "Self");
                        InvokeNative(avatar, "Special");
                        castEngaged = !selfBefore && CastButton(avatar, "Self");
                        break;
                    case "magick":
                        int boostsBefore = NativeIntMember(avatar, "mBoosts", -1);
                        string stateBefore = NativeTypeName(Read(avatar, "CurrentState"));
                        string magickCastBefore = Read(avatar, "CastType").ToString();
                        InvokeNative(avatar, "Boost");
                        int boostsAfter = NativeIntMember(avatar, "mBoosts", -1);
                        bool magickEngaged = magickCastBefore != "Magick" && Read(avatar, "CastType").ToString() == "Magick";
                        boostEngaged = boostsBefore >= 0 && boostsAfter > boostsBefore;
                        boostEngaged |= stateBefore != NativeTypeName(Read(avatar, "CurrentState"));
                        break;
                }
            }
            Hashtable after = button == "magick" ? BoostEvidence(avatar) : CombatEvidence(avatar);
            meleeEngaged = button == "attack" && pressed &&
                NativeBoolMember(avatar, "mAttacking", false) &&
                (!Object.Equals(before["attack"], after["attack"]) ||
                 !Object.Equals(before["attacking"], after["attacking"]));
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["button"] = button;
            result["pressed"] = pressed;
            result["before"] = before;
            result["after"] = after;
            result["cast_engaged"] = castEngaged;
            result["melee_engaged"] = meleeEngaged;
            result["boost_engaged"] = boostEngaged;
            result["accepted"] = pressed
                ? castEngaged || meleeEngaged || boostEngaged
                : !EqualHashtable(before, after);
            if (!(bool)result["accepted"])
                throw new SemanticException("action_not_applied", "Native combat button produced no state evidence");
            return result;
        }

        private static Hashtable CombatEvidence(object avatar)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["attack"] = Read(avatar, "mNextAttackAnimation");
            value["special"] = Read(avatar, "mNextSpecialAnimation");
            value["attacking"] = Read(avatar, "mAttacking");
            value["special_pressed"] = Read(avatar, "mSpecialPressed");
            value["force_pressed"] = Read(avatar, "mForcePressed");
            value["area_pressed"] = Read(avatar, "mAreaPressed");
            value["boost_pressed"] = Read(avatar, "mBoostPressed");
            value["queue"] = QueueFingerprint(Read(avatar, "SpellQueue"));
            object animationController = Read(avatar, "mAnimationController");
            object animationClip = Read(animationController, "AnimationClip");
            value["animation_clip"] = animationClip == null ? null : Read(animationClip, "Name");
            value["animation_time"] = Read(animationController, "Time");
            return value;
        }

        private static Hashtable BoostEvidence(object avatar)
        {
            Hashtable value = CombatEvidence(avatar);
            value["boosts"] = Read(avatar, "mBoosts");
            value["cast_type"] = Read(avatar, "CastType");
            value["state"] = NativeTypeName(Read(avatar, "CurrentState"));
            value["blocking"] = Read(avatar, "IsBlocking");
            value["status"] = Read(avatar, "CurrentStatusEffect");
            return value;
        }

        private static bool EqualHashtable(Hashtable left, Hashtable right)
        {
            if (left.Count != right.Count) return false;
            foreach (object key in left.Keys)
            {
                if (!right.ContainsKey(key) || !Object.Equals(left[key], right[key])) return false;
            }
            return true;
        }

        internal static void TickInput(float deltaSeconds)
        {
            Instance.TickInputGameThread(deltaSeconds);
        }

        private void TickInputGameThread(float deltaSeconds)
        {
            ObserveModState();
            ObserveScene();
            // Expire held semantic movement even if no further request arrives.
            if (movementActive && moveUntilTick != 0 &&
                unchecked(Environment.TickCount - moveUntilTick) >= 0)
            {
                forward = strafe = 0f;
                moveUntilTick = 0;
                movementActive = false;
                RecordGameplayEvent("movement_expire", "move", MovementEventValue(0));
            }
            if (RuntimeHooks.SemanticCanDriveInput())
            {
                RuntimeHooks.ApplySemanticAxes(forward, strafe);
                RuntimeHooks.ApplySemanticLook(yawDelta, pitchDelta);
                yawDelta = pitchDelta = 0f;
                if (jumpRequested) RuntimeHooks.ApplySemanticJump();
                jumpRequested = false;
                if (stopping) RuntimeHooks.StopSemanticMovement();
                stopping = false;
            }
            else
            {
                // Never carry movement/look across menus, cutscenes or scripted
                // locomotion. Gameplay actions have already failed structurally.
                if (movementActive)
                    RecordGameplayEvent("movement_stop", "input_unavailable", MovementEventValue(0));
                forward = strafe = yawDelta = pitchDelta = 0f;
                jumpRequested = stopping = false;
                movementActive = false;
                moveUntilTick = 0;
            }
            RuntimeHooks.UpdateSemanticMovement(forward, strafe, deltaSeconds);
        }

        internal static void CancelInput()
        {
            Instance.CancelInputGameThread();
        }

        private void CancelInputGameThread()
        {
            if (movementActive)
                RecordGameplayEvent("movement_stop", "input_error", MovementEventValue(0));
            forward = strafe = yawDelta = pitchDelta = 0f;
            jumpRequested = stopping = false;
            movementActive = false;
            moveUntilTick = 0;
            RuntimeHooks.StopSemanticMovement();
        }

        private Hashtable MovementEventValue(int duration)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["forward"] = forward;
            value["strafe"] = strafe;
            value["duration_ms"] = duration;
            return value;
        }

        private void ObserveModState()
        {
            if (!modStateKnown) return;
            bool enabled = RuntimeHooks.SemanticEnabled;
            bool hands = RuntimeHooks.SemanticHandsEnabled;
            if (enabled != lastEnabled)
                RecordGameplayEvent("enabled_changed", "set_enabled", enabled);
            if (hands != lastHandsEnabled)
                RecordGameplayEvent("hands_changed", "set_hands", hands);
            lastEnabled = enabled;
            lastHandsEnabled = hands;
        }

        private void ObserveScene()
        {
            string key = SceneKey();
            if (!sceneKnown)
            {
                sceneKnown = true;
                lastSceneKey = key;
                return;
            }
            if (key == lastSceneKey) return;
            lastSceneKey = key;
            RecordGameplayEvent("scene_changed", "scene", SceneEventValue());
        }

        internal static void MovementOverride(out float forward, out float strafe)
        {
            Instance.GetMovement(out forward, out strafe);
        }

        private void GetMovement(out float forward, out float strafe)
        {
            forward = this.forward;
            strafe = this.strafe;
        }

        // ---- Snapshot --------------------------------------------------------------

        private static Hashtable BuildState()
        {
            Hashtable root = new Hashtable(StringComparer.Ordinal);
            Hashtable mod = new Hashtable(StringComparer.Ordinal);
            mod["enabled"] = RuntimeHooks.SemanticEnabled;
            mod["hands_enabled"] = RuntimeHooks.SemanticHandsEnabled;
            mod["show_hands"] = RuntimeHooks.SemanticHandsEnabled;
            mod["remapped"] = RuntimeHooks.SemanticRemapped;
            root["mod"] = mod;
            root["game"] = GameSnapshot();
            root["startup"] = StartupSnapshot();
            root["menu"] = MenuSnapshot();
            root["ui"] = UiSnapshot();
            root["state"] = StateSnapshot();
            root["scene"] = SceneSnapshot();
            root["player"] = PlayerSnapshot();
            root["camera"] = CameraSnapshot();
            root["movement"] = MovementSnapshot();
            root["tutorial"] = TutorialSnapshot();
            root["audio"] = AudioSnapshot();
            root["render"] = RuntimeHooks.SemanticRenderSnapshot();
            root["errors"] = DiagnosticsSnapshot();
            return root;
        }

        private static Hashtable GameSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            Game game = Game.Instance;
            GameStateManager manager = GameStateManager.Instance;
            object current = manager == null ? null : manager.CurrentState;
            value["focused"] = game != null && game.Focused;
            value["game_state"] = current == null ? null : current.GetType().FullName;
            value["process_id"] = Instance.processId;
            value["started_utc"] = Instance.startedUtc.ToString("o", CultureInfo.InvariantCulture);
            return value;
        }

        private static Hashtable MenuSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            GameStateManager manager = GameStateManager.Instance;
            object current = manager == null ? null : manager.CurrentState;
            bool inMenu = IsNativeType(current, NativeMenuStateTypeName);
            value["game_state"] = NativeTypeName(current);
            value["in_menu"] = inMenu;
            value["current_menu"] = null;
            value["previous_menu"] = null;
            value["tome_state"] = null;
            value["selected"] = null;
            value["selected_enabled"] = null;
            value["num_items"] = null;
            value["items"] = null;
            value["available"] = false;
            value["takes_input"] = false;
            value["can_move"] = false;
            value["can_confirm"] = false;
            value["can_back"] = false;
            value["stable"] = false;
            value["cutscene"] = false;
            value["input_locked"] = null;
            value["stack_position"] = null;
            value["stack_size"] = null;
            value["store_showing"] = null;
            value["store_position"] = null;
            value["store_takes_input"] = null;
            value["messagebox_active"] = null;
            value["messagebox_holdoff"] = null;
            value["messagebox_count"] = null;
            value["messagebox_type"] = null;
            value["dialog_awaiting_input"] = null;
            value["controller"] = null;
            value["controller_source"] = null;
            value["controller_player_id"] = null;
            if (!inMenu) return value;
            try
            {
                object tome = NativeSingleton(NativeTomeTypeName, "Instance");
                object dialogs = NativeSingleton(NativeDialogManagerTypeName, "Instance");
                object tomeState = Read(tome, "CurrentState");
                object currentMenu = Read(tome, "CurrentMenu");
                object previousMenu = Read(tome, "PreviousMenu");
                object selected = Read(currentMenu, "CurrentlySelectedPosition");
                string tomeStateName = NativeTypeName(tomeState);
                bool stable = IsStableTomeState(tomeStateName);
                bool takesInput = MenuTakesInput(current, tome, dialogs, currentMenu);
                bool? messageboxActive = MenuFlag(dialogs, "MessageBoxActive");
                bool? messageboxHoldoff = MenuFlag(dialogs, "HoldoffInput");
                bool messageboxBlocksConfirm = messageboxActive.HasValue && messageboxActive.Value &&
                    messageboxHoldoff.HasValue && messageboxHoldoff.Value;
                value["current_menu"] = NativeTypeName(currentMenu);
                value["previous_menu"] = NativeTypeName(previousMenu);
                value["tome_state"] = tomeStateName;
                value["selected"] = selected;
                value["selected_enabled"] = SelectedItemEnabled(currentMenu, selected);
                value["num_items"] = Read(currentMenu, "NumItems");
                value["items"] = MenuItemsSnapshot(currentMenu);
                value["available"] = currentMenu != null;
                value["takes_input"] = takesInput;
                bool introConfirmOnly = !(messageboxActive.HasValue && messageboxActive.Value) &&
                    IsNativeType(currentMenu, NativeIntroMenuTypeName);
                bool closedBack = !(messageboxActive.HasValue && messageboxActive.Value) &&
                    tomeStateName == NativeTomeClosedBackTypeName;
                value["can_move"] = takesInput && !messageboxBlocksConfirm && !introConfirmOnly && !closedBack;
                value["can_confirm"] = takesInput && !messageboxBlocksConfirm;
                value["can_back"] = takesInput && !introConfirmOnly && !closedBack;
                value["stable"] = stable;
                value["cutscene"] = !(messageboxActive.HasValue && messageboxActive.Value) && IsCutsceneMenu(currentMenu);
                value["input_locked"] = MenuFlag(tome, "mInputLocked");
                object stackPosition = Read(tome, "mMenuStackPosition");
                value["stack_position"] = stackPosition;
                value["stack_size"] = stackPosition is int ? (object)Math.Max(0, (int)stackPosition + 1) : null;
                value["store_showing"] = MenuFlag(current, "mStoreShowing");
                value["store_position"] = Read(current, "mStorePosition");
                value["store_takes_input"] = MenuFlag(current, "StoreTakesInput");
                value["messagebox_active"] = MenuFlag(dialogs, "MessageBoxActive");
                value["messagebox_holdoff"] = MenuFlag(dialogs, "HoldoffInput");
                value["dialog_awaiting_input"] = MenuFlag(dialogs, "AwaitingInput");
                IList messageboxes = Read(dialogs, "mMessageBoxes") as IList;
                value["messagebox_count"] = messageboxes == null ? null : (object)messageboxes.Count;
                value["messagebox_type"] = messageboxes == null || messageboxes.Count == 0 ? null :
                    NativeTypeName(messageboxes[messageboxes.Count - 1]);
                string controllerSource;
                object controller = ResolveMenuController(out controllerSource);
                value["controller"] = NativeTypeName(controller);
                value["controller_source"] = controllerSource;
                object player = Read(controller, "Player");
                value["controller_player_id"] = player == null ? null : Read(player, "ID");
            }
            catch (Exception error)
            {
                RecordError("state.menu", error);
                value["snapshot_error"] = SafeMessage(error);
            }
            return value;
        }

        private static ArrayList MenuItemsSnapshot(object menu)
        {
            IList source = Read(menu, "mMenuItems") as IList;
            if (source == null) return null;
            ArrayList items = new ArrayList(source.Count);
            for (int index = 0; index < source.Count; ++index)
            {
                object item = source[index];
                if (item == null) continue;
                Hashtable snapshot = new Hashtable(StringComparer.Ordinal);
                object textId = Read(item, "TextID");
                snapshot["index"] = index;
                snapshot["type"] = NativeTypeName(item);
                snapshot["enabled"] = Read(item, "Enabled");
                snapshot["selected"] = Read(item, "Selected");
                snapshot["text_id"] = textId is int || textId is long ? textId : null;
                snapshot["tag"] = Read(item, "Tag") as string;
                items.Add(snapshot);
            }
            return items;
        }

        private static object SelectedItemEnabled(object menu, object selected)
        {
            if (!(selected is int)) return null;
            IList items = Read(menu, "mMenuItems") as IList;
            int index = (int)selected;
            if (items == null || index < 0 || index >= items.Count) return null;
            object enabled = Read(items[index], "Enabled");
            return enabled is bool ? enabled : null;
        }

        private static Hashtable StateSnapshot()
        {
            PlayState state = CurrentPlayState();
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["play_state"] = state != null;
            value["initialized"] = state != null && state.Initialized;
            value["paused"] = state != null && state.IsPaused;
            value["cutscene"] = state != null && state.IsInCutscene;
            value["level_loaded"] = state != null && state.Level != null && state.Level.CurrentScene != null;
            value["playing"] = false;
            try { value["playing"] = Player.Local != null && Player.Local.Playing; }
            catch (Exception error) { RecordError("state.playing", error); }
            value["gameplay_available"] = GameplayReason(state) == null;
            return value;
        }

        private static Hashtable SceneSnapshot()
        {
            PlayState state = CurrentPlayState();
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["name"] = state != null && state.Level != null ? state.Level.Name : null;
            value["scene_name"] = state != null && state.Level != null && state.Level.CurrentScene != null ?
                state.Level.CurrentScene.Name : null;
            value["scene_id"] = state != null && state.Level != null && state.Level.CurrentScene != null ?
                (object)state.Level.CurrentScene.ID : null;
            value["busy"] = state != null && state.Level != null ? (object)state.Level.Busy : null;
            value["load_task_count"] = Game.Instance == null ? (object)null : Game.Instance.LoadTaskCount;
            value["areas"] = state != null && state.Level != null && state.Level.CurrentScene != null ?
                SemanticSceneCatalog.GetAreas(state.Level.Name, state.Level.CurrentScene.Name) : new string[0];
            // Read only the aggregate conditions used by the stock monastery
            // exit. Never run Count(), update triggers, or mutate scene state.
            if (String.Equals(value["scene_name"] as string,"sw_s3",StringComparison.OrdinalIgnoreCase) &&
                !state.Level.Busy)
            {
                try
                {
                    GameScene scene = state.Level.CurrentScene;
                    MethodInfo hash = typeof(Game).Assembly.GetType("Magicka.Helper").GetMethod("GetHashCodeCustom");
                    int fight = (int)hash.Invoke(null,new object[]{"monastery_fight"});
                    int type = (int)hash.Invoke(null,new object[]{"necromancer"});
                    value["monastery_fight"] = state.Level.GetCounterValue(fight);
                    value["monastery_present"] = scene.GetTriggerArea(GameScene.ANYAREA).GetCount(type);
                }
                catch (Exception) { value["monastery_present"] = null; }
            }
            return value;
        }

        private static Hashtable PlayerSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            Avatar avatar = SafeAvatar();
            value["available"] = avatar != null;
            value["alive"] = false;
            if (avatar == null) return value;
            try
            {
                object dead = Read(avatar, "Dead");
                value["dead"] = dead ?? false;
                value["alive"] = dead is bool && !(bool)dead;
                object player = Read(avatar, "Player");
                value["id"] = player == null ? null : Read(player, "ID");
                value["name"] = Read(avatar, "Name");
                value["weapon"] = player == null ? null : Read(player, "Weapon");
                value["staff"] = player == null ? null : Read(player, "Staff");
                value["position"] = Vector(avatar.Position);
                value["direction"] = Vector(avatar.Direction);
                value["hit_points"] = Read(avatar, "HitPoints");
                value["max_hit_points"] = Read(avatar, "MaxHitPoints");
                value["normalized_hit_points"] = Read(avatar, "NormalizedHitPoints");
                object currentState = Read(avatar, "CurrentState");
                value["current_state"] = currentState == null ? null : currentState.GetType().FullName;
                object animation = Read(avatar, "CurrentAnimation");
                value["current_animation"] = animation == null ? null : animation.ToString();
                value["chanting"] = Read(avatar, "Chanting");
                value["spell_to_cast"] = SpellSnapshot(Read(avatar, "SpellToCast"));
                value["spell_queue"] = QueueSnapshot(Read(avatar, "SpellQueue"));
                value["spell"] = SpellSnapshot(Read(avatar, "Spell"));
                object castType = Read(avatar, "CastType");
                value["cast_type"] = castType == null ? null : castType.ToString();
                object status = Read(avatar, "CurrentStatusEffect");
                value["current_status_effect"] = status == null ? null : status.ToString();
                value["equipment"] = EquipmentSnapshot(Read(avatar, "Equipment") as Array);
                value["is_gripped"] = Read(avatar, "IsGripped");
                value["is_self_shielded"] = Read(avatar, "IsSelfShielded");
                value["body"] = BodySnapshot(Read(avatar, "CharacterBody"));
            }
            catch (Exception error)
            {
                RecordError("state.player", error);
                value["snapshot_error"] = SafeMessage(error);
            }
            return value;
        }

        private static Hashtable CameraSnapshot()
        {
            PlayState state = CurrentPlayState();
            Magicka.Graphics.MagickCamera camera = state == null ? null : state.Camera;
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["available"] = camera != null;
            value["yaw"] = RuntimeHooks.ViewYaw;
            value["pitch"] = RuntimeHooks.ViewPitch;
            value["fov"] = RuntimeHooks.ViewFov;
            value["render_active"] = RuntimeHooks.RenderActive;
            value["view_mode"] = RuntimeHooks.CameraName;
            value["shoulder_visible"] = RuntimeHooks.ShoulderVisible;
            if (camera != null)
            {
                value["position"] = Vector(camera.Position);
                value["direction"] = Vector(camera.Direction);
                value["up"] = Vector(camera.Up);
            }
            return value;
        }

        private static Hashtable MovementSnapshot()
        {
            SemanticBridge bridge = Instance;
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["forward"] = bridge.forward;
            value["strafe"] = bridge.strafe;
            value["active"] = bridge.movementActive;
            value["input_available"] = RuntimeHooks.SemanticCanDriveInput();
            value["until_tick"] = bridge.moveUntilTick;
            return value;
        }

        private static Hashtable TutorialSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            object manager = ReadStaticMember(NativeType(NativeTutorialManagerTypeName), "mSingelton");
            value["available"] = manager != null;
            value["enabled_elements_mask"] = null;
            value["elements"] = new Hashtable(StringComparer.Ordinal);
            value["enabled_element_names"] = new ArrayList();
            value["cast_types"] = new Hashtable(StringComparer.Ordinal);
            value["push_enabled"] = null;
            if (manager == null)
            {
                value["unavailable_reason"] = "Native tutorial manager has not been created";
                return value;
            }
            try
            {
                object elements = Read(manager, "mEnabledElements");
                if (!(elements is Magicka.Elements))
                    throw new SemanticException("snapshot_error", "Native tutorial element mask is unavailable");
                int mask = (int)(Magicka.Elements)elements;
                value["enabled_elements_mask"] = mask;
                string[] elementNames = new string[] { "earth", "water", "cold", "fire", "lightning", "arcane", "life", "shield" };
                int[] elementBits = new int[] { 1, 2, 4, 8, 16, 32, 64, 128 };
                Hashtable elementStates = new Hashtable(StringComparer.Ordinal);
                ArrayList enabledNames = new ArrayList();
                for (int i = 0; i < elementNames.Length; ++i)
                {
                    bool enabled = (mask & elementBits[i]) != 0;
                    elementStates[elementNames[i]] = enabled;
                    if (enabled) enabledNames.Add(elementNames[i]);
                }
                value["elements"] = elementStates;
                value["enabled_element_names"] = enabledNames;
                Array castTypes = Read(manager, "mEnabledCastTypes") as Array;
                if (castTypes == null || castTypes.Length != 6)
                    throw new SemanticException("snapshot_error", "Native tutorial cast-type state is unavailable");
                string[] castNames = new string[] { "none", "blast", "force", "area", "self", "weapon", "magick" };
                Hashtable castStates = new Hashtable(StringComparer.Ordinal);
                for (int i = 0; i < castNames.Length; ++i)
                {
                    int index = i <= 1 ? 0 : i - 1;
                    object enabled = castTypes.GetValue(index);
                    castStates[castNames[i]] = enabled is bool ? (object)(bool)enabled : null;
                }
                value["cast_types"] = castStates;
                value["push_enabled"] = Read(manager, "mPushEnabled");
            }
            catch (Exception error)
            {
                RecordError("state.tutorial", error);
                value["snapshot_error"] = SafeMessage(error);
            }
            return value;
        }

        private static Hashtable AudioSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            object manager = ReadStaticMember(NativeType(NativeAudioManagerTypeName), "instance");
            value["available"] = manager != null;
            value["manager_present"] = manager != null;
            value["engine"] = null;
            value["sound_banks"] = null;
            value["wave_banks"] = null;
            value["sound_map_count"] = null;
            value["sound_volume"] = null;
            value["music_volume"] = null;
            value["initialized_banks"] = null;
            value["init_thread"] = null;
            value["active_cues"] = null;
            value["group_pause_cues"] = null;
            value["current_music"] = null;
            value["old_music"] = null;
            value["scene_audio"] = null;
            if (manager == null)
            {
                value["unavailable_reason"] = "Native audio manager has not been created";
                return value;
            }
            try
            {
                value["engine"] = AudioEngineSnapshot(Read(manager, "engine"));
                value["sound_banks"] = AudioBankArraySnapshot(Read(manager, "soundBank"), false);
                value["wave_banks"] = AudioBankArraySnapshot(Read(manager, "waveBank"), true);
                object soundMap = Read(manager, "mDictSound");
                ICollection soundMapCollection = soundMap as ICollection;
                value["sound_map_count"] = soundMapCollection == null ? null : (object)soundMapCollection.Count;
                value["sound_volume"] = Read(manager, "mSoundVolume");
                value["music_volume"] = Read(manager, "mMusicVolume");
                object banks = Read(manager, "mInitializedBanks");
                value["initialized_banks"] = banks == null ? null : banks.ToString();
                value["init_thread"] = AudioThreadSnapshot(Read(manager, "mInitThread"));
                value["active_cues"] = CueAggregateSnapshot(Read(manager, "mActiveCues"));
                value["group_pause_cues"] = CueAggregateSnapshot(Read(manager, "mGroupPause"));
                value["current_music"] = CueSnapshot(Read(manager, "currentMusic"));
                value["old_music"] = CueSnapshot(Read(manager, "oldMusic"));
                value["scene_audio"] = SceneAudioSnapshot();
            }
            catch (Exception error)
            {
                RecordError("state.audio", error);
                value["snapshot_error"] = SafeMessage(error);
            }
            return value;
        }

        private static Hashtable AudioEngineSnapshot(object engine)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["available"] = engine != null;
            value["disposed"] = engine == null ? null : Read(engine, "IsDisposed");
            return value;
        }

        private static ArrayList AudioBankArraySnapshot(object source, bool waveBank)
        {
            Array banks = source as Array;
            if (banks == null) return null;
            ArrayList result = new ArrayList(banks.Length);
            for (int i = 0; i < banks.Length; ++i)
            {
                object bank = banks.GetValue(i);
                Hashtable item = new Hashtable(StringComparer.Ordinal);
                item["index"] = i;
                item["available"] = bank != null;
                object disposed = bank == null ? null : Read(bank, "IsDisposed");
                item["disposed"] = disposed;
                bool dead = disposed is bool && (bool)disposed;
                item["in_use"] = bank == null || dead ? null : Read(bank, "IsInUse");
                if (waveBank) item["prepared"] = bank == null || dead ? null : Read(bank, "IsPrepared");
                result.Add(item);
            }
            return result;
        }

        private static Hashtable AudioThreadSnapshot(object tracked)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            object thread = Read(tracked, "mThread");
            value["available"] = thread != null;
            value["name"] = thread == null ? null : Read(thread, "Name");
            value["alive"] = thread is Thread ? (object)((Thread)thread).IsAlive : null;
            value["state"] = thread is Thread ? (object)((Thread)thread).ThreadState.ToString() : null;
            return value;
        }

        private static Hashtable CueSnapshot(object cue)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["available"] = cue != null;
            value["name"] = null;
            value["played"] = null;
            value["created"] = null;
            value["preparing"] = null;
            value["prepared"] = null;
            value["playing"] = null;
            value["stopping"] = null;
            value["stopped"] = null;
            value["paused"] = null;
            value["disposed"] = null;
            if (cue == null) return value;
            try
            {
                object disposed = Read(cue, "IsDisposed");
                value["disposed"] = disposed;
                value["name"] = Read(cue, "Name");
                value["played"] = Read(cue, "played");
                if (disposed is bool && (bool)disposed) return value;
                value["created"] = Read(cue, "IsCreated");
                value["preparing"] = Read(cue, "IsPreparing");
                value["prepared"] = Read(cue, "IsPrepared");
                value["playing"] = Read(cue, "IsPlaying");
                value["stopping"] = Read(cue, "IsStopping");
                value["stopped"] = Read(cue, "IsStopped");
                value["paused"] = Read(cue, "IsPaused");
            }
            catch (Exception error)
            {
                RecordError("state.audio.cue", error);
                value["snapshot_error"] = SafeMessage(error);
            }
            return value;
        }

        private static Hashtable CueAggregateSnapshot(object source)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["available"] = source != null;
            value["count"] = null;
            value["played_count"] = null;
            value["playing_count"] = null;
            value["paused_count"] = null;
            value["disposed_count"] = null;
            value["active"] = new ArrayList();
            if (source == null) return value;
            IEnumerable sequence = source as IEnumerable;
            if (sequence == null) return value;
            int count = 0;
            int played = 0;
            int playing = 0;
            int paused = 0;
            int disposed = 0;
            ArrayList active = new ArrayList();
            ArrayList snapshot;
            lock (source)
            {
                ICollection cueCollection = source as ICollection;
                if (cueCollection == null) return value;
                snapshot = new ArrayList(cueCollection);
            }
            foreach (object cue in snapshot)
            {
                ++count;
                Hashtable item = CueSnapshot(cue);
                if (item["played"] is bool && (bool)item["played"]) ++played;
                if (item["playing"] is bool && (bool)item["playing"]) ++playing;
                if (item["paused"] is bool && (bool)item["paused"]) ++paused;
                if (item["disposed"] is bool && (bool)item["disposed"]) ++disposed;
                if ((item["playing"] is bool && (bool)item["playing"] ||
                    item["paused"] is bool && (bool)item["paused"]) && active.Count < 32)
                    active.Add(item);
            }
            value["count"] = count;
            value["played_count"] = played;
            value["playing_count"] = playing;
            value["paused_count"] = paused;
            value["disposed_count"] = disposed;
            value["active"] = active;
            return value;
        }

        private static Hashtable SceneAudioSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            PlayState state = CurrentPlayState();
            object scene = state == null || state.Level == null ? null : (object)state.Level.CurrentScene;
            value["available"] = scene != null;
            value["global_count"] = null;
            value["locator_count"] = null;
            value["global_cues"] = null;
            value["locator_cues"] = null;
            if (scene == null) return value;
            IDictionary globals = Read(scene, "mGlobalSounds") as IDictionary;
            IDictionary locators = Read(scene, "mSounds") as IDictionary;
            value["global_count"] = globals == null ? null : (object)globals.Count;
            value["locator_count"] = locators == null ? null : (object)locators.Count;
            value["global_cues"] = SceneCueAggregate(globals);
            value["locator_cues"] = SceneCueAggregate(locators);
            return value;
        }

        private static Hashtable SceneCueAggregate(IDictionary source)
        {
            if (source == null) return null;
            ArrayList cues = new ArrayList(source.Count);
            foreach (object entry in source.Values)
                cues.Add(Read(entry, "mCue"));
            return CueAggregateSnapshot(cues);
        }

        private static Hashtable BodySnapshot(object body)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            if (body == null) { value["available"] = false; return value; }
            value["available"] = true;
            value["movement"] = VectorLike(Read(body, "Movement"));
            value["desired_direction"] = VectorLike(Read(body, "DesiredDirection"));
            value["normalized_velocity"] = Read(body, "NormalizedVelocity");
            value["max_velocity"] = Read(body, "MaxVelocity");
            value["velocity"] = VectorLike(Read(body, "Velocity"));
            value["is_touching_ground"] = Read(body, "IsTouchingGround");
            return value;
        }

        private static Hashtable SpellSnapshot(object spell)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            if (spell == null) { value["available"] = false; return value; }
            value["available"] = true;
            object element = Read(spell, "Element");
            value["element"] = element == null ? null : element.ToString();
            MethodInfo spellType = spell.GetType().GetMethod("GetSpellType",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            object typeValue = spellType == null ? null : spellType.Invoke(spell, null);
            value["spell_type"] = typeValue == null ? null : typeValue.ToString();
            string[] magnitudes = new string[] {
                "EarthMagnitude", "WaterMagnitude", "ColdMagnitude", "FireMagnitude",
                "LightningMagnitude", "ArcaneMagnitude", "LifeMagnitude", "ShieldMagnitude",
                "IceMagnitude", "SteamMagnitude", "PoisonMagnitude"
            };
            Hashtable magnitudeValues = new Hashtable(StringComparer.Ordinal);
            for (int i = 0; i < magnitudes.Length; ++i)
                magnitudeValues[magnitudes[i]] = Read(spell, magnitudes[i]);
            value["magnitudes"] = magnitudeValues;
            return value;
        }

        private static ArrayList QueueSnapshot(object queue)
        {
            ArrayList result = new ArrayList();
            IEnumerable sequence = queue as IEnumerable;
            if (sequence == null) return result;
            foreach (object spell in sequence) result.Add(SpellSnapshot(spell));
            return result;
        }

        private static ArrayList EquipmentSnapshot(Array equipment)
        {
            ArrayList result = new ArrayList();
            if (equipment == null) return result;
            foreach (object attachment in equipment)
            {
                Hashtable entry = new Hashtable(StringComparer.Ordinal);
                object item = Read(attachment, "Item");
                entry["item"] = item == null ? null : item.GetType().FullName;
                object weapon = item == null ? null : Read(item, "Weapon");
                object weaponClass = item == null ? null : Read(item, "WeaponClass");
                entry["weapon"] = weapon == null ? null : weapon.ToString();
                entry["weapon_class"] = weaponClass == null ? null : weaponClass.ToString();
                entry["cooling_down"] = item == null ? false : Read(item, "IsCoolingdown");
                entry["spell_charged"] = item == null ? false : Read(item, "SpellCharged");
                result.Add(entry);
            }
            return result;
        }

        private static Hashtable DiagnosticsSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            ArrayList list;
            lock (Instance.sync)
            {
                list = new ArrayList(Instance.events);
                list.Add(Event("queued_requests", null, Instance.requests.Count));
                list.Add(Event("pipe_listening", null, Instance.listener != null && Instance.listener.IsAlive));
            }
            value["events"] = list;
            value["diagnostics"] = list;
            value["event_capacity"] = EventCapacity;
            return value;
        }

        private static Hashtable BuildEvents(Hashtable parameters)
        {
            Hashtable source = parameters ?? new Hashtable(StringComparer.Ordinal);
            RequireAllowedFields(source, "limit", "types");
            int limit = source.ContainsKey("limit") ? RequiredInt(source, "limit", 1, 1000) : 100;
            ArrayList types = source.ContainsKey("types") ? RequiredEventTypes(source["types"]) : null;
            ArrayList list;
            lock (Instance.sync) list = new ArrayList(Instance.events);
            ArrayList selected = new ArrayList();
            foreach (object entry in list)
            {
                Hashtable item = entry as Hashtable;
                if (item == null) continue;
                if (types != null && !ContainsEventType(types, item["type"] as string)) continue;
                selected.Add(item);
            }
            // The ring is oldest-to-newest. Keep the newest matching suffix in
            // chronological order, whether or not a type filter was supplied.
            while (selected.Count > limit) selected.RemoveAt(0);
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["events"] = selected;
            value["capacity"] = EventCapacity;
            value["limit"] = limit;
            value["returned"] = selected.Count;
            return value;
        }

        private static ArrayList RequiredEventTypes(object value)
        {
            if (!(value is ArrayList)) throw new SemanticException("invalid_params", "types must be an array");
            ArrayList source = (ArrayList)value;
            if (source.Count < 1 || source.Count > 32)
                throw new SemanticException("invalid_params", "types must contain 1..32 entries");
            ArrayList result = new ArrayList(source.Count);
            foreach (object entry in source)
            {
                if (!(entry is string) || ((string)entry).Length < 1 || ((string)entry).Length > 64)
                    throw new SemanticException("invalid_params", "Each event type must be a string of 1..64 characters");
                string name = (string)entry;
                if (result.Contains(name))
                    throw new SemanticException("invalid_params", "types must not contain duplicates");
                result.Add(name);
            }
            return result;
        }

        private static bool ContainsEventType(ArrayList types, string name)
        {
            if (name == null) return false;
            foreach (object entry in types)
                if (string.Equals(name, (string)entry, StringComparison.Ordinal)) return true;
            return false;
        }

        private static Hashtable Event(string type, string detail, object value)
        {
            Hashtable item = new Hashtable(StringComparer.Ordinal);
            item["type"] = type;
            item["utc"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            if (detail != null) item["detail"] = detail;
            if (value != null) item["value"] = value;
            return item;
        }

        private void RecordGameplayEvent(string type, string detail, object value)
        {
            RecordEvent(Event(type, detail, value));
        }

        private void RecordEvent(Hashtable item)
        {
            lock (sync)
            {
                while (events.Count >= EventCapacity) events.Dequeue();
                events.Enqueue(item);
            }
        }

        internal static void RecordError(string location, Exception error)
        {
            Instance.RecordErrorGameOrPipe(location, error);
        }

        private void RecordErrorGameOrPipe(string location, Exception error)
        {
            Hashtable item = Event("error", location, SafeMessage(error));
            item["exception"] = error.GetType().FullName;
            SemanticException semantic = error as SemanticException;
            if (semantic != null) item["code"] = semantic.Code;
            RecordEvent(item);
        }

        private static string SafeMessage(Exception error)
        {
            Exception detail = error;
            while (detail is TargetInvocationException && detail.InnerException != null)
                detail = detail.InnerException;
            if (detail is SemanticException) return detail.Message;
            return detail.GetType().Name + ": " + detail.Message;
        }

        // ---- Native access helpers (game thread only for object methods) ----------

        private sealed class GameContext
        {
            internal readonly Avatar Avatar;
            internal readonly int QueueBefore;
            internal GameContext(Avatar avatar, int queueBefore) { Avatar = avatar; QueueBefore = queueBefore; }
        }

        private static PlayState CurrentPlayState()
        {
            object manager = ExistingNativeSingleton("Magicka.GameLogic.GameStates.GameStateManager");
            return manager == null ? null : Read(manager, "CurrentState") as PlayState;
        }

        private static string GameplayReason(PlayState state)
        {
            if (!NativeNetworkOffline()) return "Semantic gameplay is available only offline";
            if (state == null) return "PlayState is unavailable";
            if (state.IsPaused) return "Game is paused";
            if (state.IsInCutscene) return "Cutscene owns gameplay";
            if (state.Busy) return "Native PlayState is busy";
            if (state.IsGameEnded) return "Native game has ended";
            if (!state.Initialized) return "PlayState is not initialized";
            if (!Game.Instance.RenderingEnabled) return "Native rendering is disabled";
            if (PolygonHead.RenderManager.Instance.IsTransitionActive) return "Native scene transition is active";
            if (state.Level == null || state.Level.CurrentScene == null) return "Level/scene is unavailable";
            Player player = Player.Local;
            if (player == null || !player.Playing || player.Avatar == null) return "Local playing player/avatar is unavailable";
            if (player.Avatar.Dead) return "Avatar is dead";
            return null;
        }

        private static GameContext RequireGameplay()
        {
            PlayState state = CurrentPlayState();
            string reason = GameplayReason(state);
            if (reason != null) throw new SemanticException("gameplay_unavailable", reason);
            Avatar avatar = Player.Local.Avatar;
            if (!RuntimeHooks.SemanticGameplayAllowed(avatar))
                throw new SemanticException("gameplay_unavailable", "Native gameplay input is blocked or locomotion is scripted");
            return new GameContext(avatar, QueueCount(avatar));
        }

        private static Avatar SafeAvatar()
        {
            try
            {
                PlayState state = CurrentPlayState();
                Player player = Player.Local;
                return state != null && player != null && player.Playing ? player.Avatar : null;
            }
            catch (Exception error) { RecordError("state.player", error); return null; }
        }

        private static Hashtable LoadSceneAction(Hashtable parameters, GameContext context)
        {
            string requestedScene = RequiredSemanticName(parameters, "scene");
            string requestedArea = RequiredSemanticName(parameters, "area");
            if (!NativeNetworkOffline())
                throw new SemanticException("action_rejected", "load_scene is available only offline");
            PlayState state = CurrentPlayState();
            if (state == null || state.Level == null)
                throw new SemanticException("action_rejected", "Native PlayState/Level is unavailable");
            Level level = state.Level;
            if (state.Busy || state.IsGameEnded || !state.Initialized || !Game.Instance.RenderingEnabled ||
                PolygonHead.RenderManager.Instance.IsTransitionActive)
                throw new SemanticException("action_rejected", "Native state cannot start a scene transition");
            if (level.Busy)
                throw new SemanticException("action_rejected", "Native Level is busy");
            if (Game.Instance.LoadTaskCount != 0)
                throw new SemanticException("action_rejected", "Native content loader still has pending tasks");
            GameScene target = null;
            foreach (GameScene scene in level.Scenes)
            {
                if (string.Equals(scene.Name, requestedScene, StringComparison.OrdinalIgnoreCase))
                {
                    target = scene;
                    break;
                }
            }
            if (target == null)
                throw new SemanticException("action_rejected", "Scene is not present in the current native Level");
            if (!SemanticSceneCatalog.Contains(level.Name, target.Name, requestedArea))
                throw new SemanticException("action_rejected", "Scene/area is not in the source-XNB allowlist");
            string canonicalArea = null;
            foreach (string area in SemanticSceneCatalog.GetAreas(level.Name, target.Name))
            {
                if (string.Equals(area, requestedArea, StringComparison.OrdinalIgnoreCase))
                {
                    canonicalArea = area;
                    break;
                }
            }
            if (canonicalArea == null)
                throw new SemanticException("action_rejected", "Source-XNB scene has no safe spawn area");
            if (string.Equals(canonicalArea, "exit", StringComparison.OrdinalIgnoreCase))
                throw new SemanticException("action_rejected", "Standard exit locators are not safe semantic spawn areas");
            Instance.CancelInputGameThread();
            RuntimeHooks.CancelSemanticInput();
            InvokeNative(context.Avatar, "AttackRelease");
            InvokeNative(context.Avatar, "ForceReleased");
            InvokeNative(context.Avatar, "AreaReleased");
            InvokeNative(context.Avatar, "SpecialRelease");
            level.GoToScene(new SpawnPoint(target.Name, canonicalArea, true), Transitions.None, 0f, false, null);
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["accepted"] = true;
            result["level"] = level.Name;
            result["scene"] = target.Name;
            result["area"] = canonicalArea;
            result["native_transition"] = Transitions.None.ToString();
            result["released_inputs"] = new string[] { "movement", "jump", "look", "attack", "force", "area", "self" };
            return result;
        }

        private static string RequiredSemanticName(Hashtable parameters, string key)
        {
            string value = StringValue(parameters, key, null);
            if (string.IsNullOrEmpty(value) || value.Length > 128 || value != value.Trim())
                throw new SemanticException("invalid_params", key + " must be a non-empty name of at most 128 characters");
            foreach (char character in value)
            {
                bool allowed = (character >= 'a' && character <= 'z') || (character >= 'A' && character <= 'Z') ||
                    (character >= '0' && character <= '9') || character == '_' || character == '.' || character == '-';
                if (!allowed)
                    throw new SemanticException("invalid_params", key + " contains an unsupported character");
            }
            return value;
        }

        private const string NativeCompanyStateTypeName = "Magicka.GameLogic.GameStates.CompanyState";
        private const string NativeTutorialManagerTypeName = "Magicka.Graphics.TutorialManager";
        private const string NativeAudioManagerTypeName = "Magicka.Audio.AudioManager";
        private const string NativePersistentStateTypeName = "Magicka.GameLogic.GameStates.Persistent.PersistentGameState";
        private const string NativePdxLoginTypeName = "Magicka.Achievements.PdxLoginWindow";
        private const string NativePdxWidgetTypeName = "Magicka.Achievements.PdxWidget";

        private static Hashtable StartupSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            GameStateManager manager = GameStateManager.Instance;
            object current = manager == null ? null : manager.CurrentState;
            bool available = IsNativeType(current, NativeCompanyStateTypeName);
            value["available"] = available;
            value["screen"] = null;
            value["countdown"] = null;
            value["skip_requested"] = null;
            value["can_continue"] = available;
            value["load_task_count"] = Game.Instance == null ? (object)null : Game.Instance.LoadTaskCount;
            if (!available) return value;
            try
            {
                Delegate update = Read(current, "mCurrentUpdate") as Delegate;
                value["screen"] = update == null || update.Method == null ? null : update.Method.Name;
                value["countdown"] = Read(current, "mCountDown");
                value["skip_requested"] = MenuFlag(current, "mSkip");
            }
            catch (Exception error)
            {
                RecordError("state.startup", error);
                value["snapshot_error"] = SafeMessage(error);
            }
            return value;
        }

        private static Hashtable StartupContinueAction()
        {
            GameStateManager manager = GameStateManager.Instance;
            object current = manager == null ? null : manager.CurrentState;
            if (!IsNativeType(current, NativeCompanyStateTypeName))
                throw new SemanticException("action_rejected", "startup_continue requires the native CompanyState");
            Delegate update = Read(current, "mCurrentUpdate") as Delegate;
            InvokeMenuNative(current, "SkipScreen", new object[0]);
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["accepted"] = true;
            result["native_method"] = "SkipScreen";
            result["screen"] = update == null || update.Method == null ? null : update.Method.Name;
            result["skip_requested"] = MenuFlag(current, "mSkip") == true;
            return result;
        }

        // ---- Native menu/Tome: только game thread и существующие controller actions ----------

        private const string NativeMenuStateTypeName = "Magicka.GameLogic.GameStates.MenuState";
        private const string NativeIntroMenuTypeName = "Magicka.GameLogic.GameStates.Menu.Main.SubMenuIntro";
        private const string NativeTomeTypeName = "Magicka.GameLogic.UI.Tome";
        private const string NativeDialogManagerTypeName = "Magicka.GameLogic.UI.DialogManager";
        private const string NativeControlManagerTypeName = "Magicka.GameLogic.Controls.ControlManager";
        private const string NativeKeyboardMouseControllerTypeName = "Magicka.GameLogic.Controls.KeyboardMouseController";
        private const string NativeControllerDirectionTypeName = "Magicka.ControllerDirection";
        private const string NativeTomeClosedStateTypeName = "Magicka.GameLogic.UI.Tome+ClosedState";
        private const string NativeTomeClosedBackTypeName = "Magicka.GameLogic.UI.Tome+ClosedBack";
        private const string NativeTomeOpenStateTypeName = "Magicka.GameLogic.UI.Tome+OpenState";

        private sealed class MenuContext
        {
            internal readonly object MenuState;
            internal readonly object Tome;
            internal readonly object Dialogs;
            internal readonly object CurrentMenu;
            internal readonly string TomeStateName;
            internal readonly bool MessageboxActive;
            internal readonly object Controller;
            internal readonly string ControllerSource;
            internal MenuContext(object menuState, object tome, object dialogs, object currentMenu,
                string tomeStateName, bool messageboxActive, object controller, string controllerSource)
            {
                MenuState = menuState;
                Tome = tome;
                Dialogs = dialogs;
                CurrentMenu = currentMenu;
                TomeStateName = tomeStateName;
                MessageboxActive = messageboxActive;
                Controller = controller;
                ControllerSource = controllerSource;
            }
        }

        private static Hashtable MenuInputAction(Hashtable parameters)
        {
            string direction = RequiredChoice(parameters, "direction",
                "up", "down", "left", "right", "confirm", "back");
            MenuContext context = RequireMenuContext(direction);
            string nativeMethod;
            if (context.MessageboxActive)
            {
                if (direction == "confirm")
                {
                    nativeMethod = "ControllerSelect";
                    InvokeMenuNative(context.Dialogs, nativeMethod, context.Controller);
                }
                else if (direction == "back")
                {
                    nativeMethod = "ControllerEsc";
                    InvokeMenuNative(context.Dialogs, nativeMethod, context.Controller);
                }
                else
                {
                    nativeMethod = "ControllerMove";
                    InvokeMenuNative(context.Dialogs, nativeMethod, context.Controller, MenuDirection(direction));
                }
            }
            else if (direction == "confirm")
            {
                nativeMethod = "ControllerA";
                InvokeMenuNative(context.Tome, nativeMethod, context.Controller);
            }
            else if (direction == "back")
            {
                nativeMethod = "ControllerB";
                InvokeMenuNative(context.Tome, nativeMethod, context.Controller);
            }
            else
            {
                nativeMethod = "ControllerMovement";
                InvokeMenuNative(context.Tome, nativeMethod, context.Controller, MenuDirection(direction));
            }
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["direction"] = direction;
            result["accepted"] = true;
            result["route"] = context.MessageboxActive ? "messagebox" : "tome";
            result["native_method"] = nativeMethod;
            result["messagebox_active"] = context.MessageboxActive;
            result["current_menu"] = NativeTypeName(context.CurrentMenu);
            result["tome_state"] = context.TomeStateName;
            result["controller"] = NativeTypeName(context.Controller);
            result["controller_source"] = context.ControllerSource;
            return result;
        }

        private static MenuContext RequireMenuContext(string direction)
        {
            RequireInputOwnership();
            object manager = ExistingNativeSingleton("Magicka.GameLogic.GameStates.GameStateManager");
            object menuState = manager == null ? null : Read(manager, "CurrentState");
            object dialogs = NativeSingleton(NativeDialogManagerTypeName, "Instance");
            bool messageboxActive = RequiredNativeFlag(dialogs, "MessageBoxActive", "messagebox state");
            bool messageboxHoldoff = RequiredNativeFlag(dialogs, "HoldoffInput", "messagebox holdoff");
            if (messageboxActive)
            {
                if (messageboxHoldoff && direction != "back")
                    throw new SemanticException("action_rejected", "Native messagebox input is in its holdoff period");
                string messageboxControllerSource;
                object messageboxController = ResolveMenuController(out messageboxControllerSource);
                return new MenuContext(menuState, null, dialogs, null, null,
                    true, messageboxController, messageboxControllerSource);
            }
            if (!IsNativeType(menuState, NativeMenuStateTypeName))
                throw new SemanticException("action_rejected", "menu_input requires the native MenuState or an active messagebox");
            bool? tomeTakesInput = MenuFlag(menuState, "TomeTakesInput");
            if (!tomeTakesInput.HasValue || !tomeTakesInput.Value)
                throw new SemanticException("action_rejected", "Native MenuState does not take Tome input");
            bool? storeShowing = MenuFlag(menuState, "mStoreShowing");
            bool? storeTakesInput = MenuFlag(menuState, "StoreTakesInput");
            if (!storeShowing.HasValue || !storeTakesInput.HasValue || storeShowing.Value || storeTakesInput.Value)
                throw new SemanticException("action_rejected", "Store owns native menu input");
            object tome = NativeSingleton(NativeTomeTypeName, "Instance");
            object tomeState = Read(tome, "CurrentState");
            string tomeStateName = NativeTypeName(tomeState);
            if (!IsStableTomeState(tomeStateName))
                throw new SemanticException("action_rejected", "Tome is closed for input, opening, closing or transitioning");
            bool? inputLocked = MenuFlag(tome, "mInputLocked");
            if (!inputLocked.HasValue || inputLocked.Value)
                throw new SemanticException("action_rejected", "Native Tome input is locked by an animation or page transition");
            object currentMenu = Read(tome, "CurrentMenu");
            if (IsNativeType(currentMenu, NativeIntroMenuTypeName))
            {
                if (tomeStateName != NativeTomeOpenStateTypeName)
                    throw new SemanticException("action_rejected", "Native intro confirm requires an open Tome");
                if (direction != "confirm")
                    throw new SemanticException("action_rejected", "Native intro accepts only confirm");
                bool? finishing = MenuFlag(currentMenu, "mFinish");
                if (!finishing.HasValue || finishing.Value)
                    throw new SemanticException("action_rejected", "Native intro is already finishing");
            }
            else if (IsCutsceneMenu(currentMenu))
                throw new SemanticException("action_rejected", "Cutscene menus do not accept semantic input");
            if (tomeStateName == NativeTomeOpenStateTypeName && currentMenu == null)
                throw new SemanticException("action_rejected", "Open Tome has no current native menu");
            if (tomeStateName == NativeTomeClosedBackTypeName && direction != "confirm")
                throw new SemanticException("action_rejected", "ClosedBack Tome accepts only confirm to return to its menu");
            string controllerSource;
            object controller = ResolveMenuController(out controllerSource);
            return new MenuContext(menuState, tome, dialogs, currentMenu, tomeStateName,
                false, controller, controllerSource);
        }

        private static bool MenuTakesInput(object menuState, object tome, object dialogs, object currentMenu)
        {
            if (!IsNativeType(menuState, NativeMenuStateTypeName) || tome == null || dialogs == null) return false;
            if (InputOwnershipReason() != null) return false;
            bool? messageboxActive = MenuFlag(dialogs, "MessageBoxActive");
            bool? messageboxHoldoff = MenuFlag(dialogs, "HoldoffInput");
            if (!messageboxActive.HasValue || !messageboxHoldoff.HasValue) return false;
            if (messageboxActive.Value) return true;
            bool? tomeTakesInput = MenuFlag(menuState, "TomeTakesInput");
            bool? storeShowing = MenuFlag(menuState, "mStoreShowing");
            bool? storeTakesInput = MenuFlag(menuState, "StoreTakesInput");
            if (!tomeTakesInput.HasValue || !tomeTakesInput.Value ||
                !storeShowing.HasValue || storeShowing.Value ||
                !storeTakesInput.HasValue || storeTakesInput.Value) return false;
            string tomeStateName = NativeTypeName(Read(tome, "CurrentState"));
            if (!IsStableTomeState(tomeStateName)) return false;
            bool? inputLocked = MenuFlag(tome, "mInputLocked");
            if (!inputLocked.HasValue || inputLocked.Value) return false;
            if (IsNativeType(currentMenu, NativeIntroMenuTypeName))
            {
                if (tomeStateName != NativeTomeOpenStateTypeName) return false;
                bool? finishing = MenuFlag(currentMenu, "mFinish");
                if (!finishing.HasValue || finishing.Value) return false;
            }
            else if (IsCutsceneMenu(currentMenu)) return false;
            if (tomeStateName == NativeTomeOpenStateTypeName && currentMenu == null) return false;
            return true;
        }

        private static bool IsStableTomeState(string name)
        {
            return name == NativeTomeClosedStateTypeName || name == NativeTomeClosedBackTypeName ||
                name == NativeTomeOpenStateTypeName;
        }

        private static bool IsCutsceneMenu(object menu)
        {
            if (menu == null) return false;
            string name = menu.GetType().Name;
            return name.IndexOf("Cutscene", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Intro", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static object MenuDirection(string direction)
        {
            return Enum.Parse(NativeType(NativeControllerDirectionTypeName), Capitalize(direction), false);
        }

        private static bool? MenuFlag(object target, string name)
        {
            object value = Read(target, name);
            return value is bool ? (bool?)(bool)value : null;
        }

        private static Type NativeType(string name)
        {
            Type type = typeof(Game).Assembly.GetType(name, false);
            if (type == null)
                throw new SemanticException("action_rejected", "Native menu type is unavailable: " + name);
            return type;
        }

        private static object NativeSingleton(string typeName, string propertyName)
        {
            Type type = NativeType(typeName);
            PropertyInfo property = type.GetProperty(propertyName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (property == null)
                throw new SemanticException("action_rejected", "Native singleton is unavailable: " + typeName + "." + propertyName);
            try { return property.GetValue(null, null); }
            catch (TargetInvocationException error)
            {
                Exception detail = error.InnerException ?? error;
                throw new SemanticException("action_rejected", "Native singleton failed: " + SafeMessage(detail));
            }
        }

        private static object ResolveMenuController()
        {
            string source;
            return ResolveMenuController(out source);
        }

        private static object ResolveMenuController(out string source)
        {
            source = null;
            Type type = NativeType(NativeControlManagerTypeName);
            object manager = NativeSingleton(NativeControlManagerTypeName, "Instance");
            FieldInfo lastActive = type.GetField("LastActiveController",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            object controller = lastActive == null ? null : lastActive.GetValue(null);
            if (controller != null)
            {
                source = "last_active";
                return controller;
            }
            controller = Read(manager, "MenuController");
            if (controller == null)
                throw new SemanticException("action_rejected", "No native menu controller is available");
            source = "menu";
            return controller;
        }

        private static void InvokeMenuNative(object target, string method, params object[] args)
        {
            if (target == null)
                throw new SemanticException("action_rejected", "Native menu target is unavailable for " + method);
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            int count = args == null ? 0 : args.Length;
            if (info == null || info.GetParameters().Length != count)
                throw new SemanticException("action_rejected", "Native menu method is unavailable: " +
                    target.GetType().FullName + "." + method + "()");
            try { info.Invoke(target, args); }
            catch (TargetInvocationException error)
            {
                Exception detail = error.InnerException ?? error;
                throw new SemanticException("action_rejected", "Native menu " + method + " failed: " + SafeMessage(detail));
            }
        }

        private const string NativeInGameMenuTypeName = "Magicka.GameLogic.GameStates.InGameMenus.InGameMenu";

        private static Hashtable UiSnapshot()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            PlayState state = CurrentPlayState();
            value["play_state"] = state != null;
            value["paused"] = false;
            value["cutscene"] = false;
            value["messagebox_active"] = null;
            value["messagebox_holdoff"] = null;
            value["dialog_active"] = null;
            value["dialog_awaiting_input"] = null;
            value["dialog_holdoff_seconds"] = null;
            value["dialogs"] = new ArrayList();
            value["messagebox"] = null;
            value["input_limited"] = null;
            value["player_input_locked"] = null;
            value["pause_visible"] = false;
            value["pause_background_visible"] = false;
            value["pause_background_alpha"] = null;
            value["pause_stack_size"] = 0;
            value["pause_current_menu"] = null;
            value["pause_selected"] = null;
            value["pause_items"] = new ArrayList();
            value["pause_controller"] = null;
            value["pause_controller_allowed"] = false;
            value["pause_can_navigate"] = false;
            value["pause_can_confirm"] = false;
            value["pause_can_move"] = false;
            value["pause_can_back"] = false;
            value["cutscene_skipped"] = null;
            value["cutscene_skip_tip"] = null;
            value["cutscene_skip_trigger"] = null;
            value["cutscene_timer"] = null;
            if (state == null) return value;
            try
            {
                value["paused"] = state.IsPaused;
                value["cutscene"] = state.IsInCutscene;
                object dialogs = ExistingNativeSingleton(NativeDialogManagerTypeName);
                if (dialogs != null)
                {
                    value["messagebox_active"] = Read(dialogs, "MessageBoxActive");
                    value["messagebox_holdoff"] = Read(dialogs, "HoldoffInput");
                    value["dialog_active"] = Read(dialogs, "IsDialogActive");
                    value["dialog_awaiting_input"] = Read(dialogs, "AwaitingInput");
                    value["dialog_holdoff_seconds"] = Read(dialogs, "mHoldoffInputTimer");
                    value["dialogs"] = DialogListSnapshot(dialogs);
                    value["messagebox"] = MessageboxSnapshot(dialogs);
                }
                object controls = ExistingNativeSingleton(NativeControlManagerTypeName);
                if (controls != null)
                {
                    value["input_limited"] = Read(controls, "IsInputLimited");
                    Array locks = Read(controls, "mPlayerInputLocked") as Array;
                    if (locks != null)
                    {
                        bool[] copied = new bool[locks.Length];
                        for (int i = 0; i < locks.Length; ++i) copied[i] = locks.GetValue(i) is bool && (bool)locks.GetValue(i);
                        value["player_input_locked"] = copied;
                    }
                }
                Type menuType = NativeType(NativeInGameMenuTypeName);
                value["pause_visible"] = ReadStaticMember(menuType, "Visible");
                value["pause_background_visible"] = ReadStaticMember(menuType, "sBackgroundVisible");
                value["pause_background_alpha"] = ReadStaticMember(menuType, "sBackgroundAlpha");
                ICollection stack = ReadStaticMember(menuType, "sMenuStack") as ICollection;
                value["pause_stack_size"] = stack == null ? 0 : stack.Count;
                object pauseMenu = ReadStaticMember(menuType, "CurrentMenu");
                value["pause_current_menu"] = NativeTypeName(pauseMenu);
                value["pause_selected"] = Read(pauseMenu, "mSelectedItem");
                value["pause_items"] = PauseItemsSnapshot(pauseMenu);
                object pauseController = ReadStaticMember(menuType, "sController");
                if (pauseController == null) pauseController = ResolveMenuController();
                value["pause_controller"] = NativeTypeName(pauseController);
                value["pause_controller_allowed"] = pauseController == null ? false :
                    (object)(bool)InvokeStaticNative(menuType, "IsControllerAllowed", pauseController);
                bool navigationReady = dialogs != null && PauseNavigationReason(state, dialogs, pauseController) == null;
                value["pause_can_navigate"] = navigationReady;
                value["pause_can_confirm"] = navigationReady && PauseSelectionEnabled(pauseMenu);
                value["pause_can_move"] = navigationReady && PauseHasEnabledItem(pauseMenu);
                value["pause_can_back"] = navigationReady;
                value["cutscene_skipped"] = Read(state, "mCutsceneSkipped");
                value["cutscene_skip_tip"] = Read(state, "mShowCutsceneSkipTip");
                value["cutscene_skip_trigger"] = Read(state, "mCutsceneSkipTrigger");
                value["cutscene_timer"] = Read(state, "mCutsceneTimer");
            }
            catch (Exception error)
            {
                RecordError("state.ui", error);
                value["snapshot_error"] = SafeMessage(error);
            }
            return value;
        }

        private static ArrayList DialogListSnapshot(object dialogs)
        {
            ArrayList result = new ArrayList();
            Array active = Read(dialogs, "mActiveInteracts") as Array;
            Array textBoxes = Read(dialogs, "mTextBoxes") as Array;
            if (active == null) return result;
            for (int i = 0; i < active.Length; ++i)
            {
                object interact = active.GetValue(i);
                if (interact == null) continue;
                object textBox = textBoxes != null && i < textBoxes.Length ? textBoxes.GetValue(i) : null;
                Hashtable item = new Hashtable(StringComparer.Ordinal);
                item["index"] = i;
                item["interactor"] = NativeTypeName(Read(interact, "Interactor"));
                item["current"] = Read(interact, "Current");
                item["lock_game"] = Read(interact, "LockGame");
                item["text_visible"] = Read(textBox, "Visible");
                item["text_animating"] = Read(textBox, "Animating");
                item["automatic_advance"] = Read(textBox, "AutomaticAdvance");
                result.Add(item);
            }
            return result;
        }

        private static Hashtable MessageboxSnapshot(object dialogs)
        {
            IList boxes = Read(dialogs, "mMessageBoxes") as IList;
            if (boxes == null || boxes.Count == 0) return null;
            object box = boxes[boxes.Count - 1];
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["type"] = NativeTypeName(box);
            value["count"] = boxes.Count;
            value["dead"] = Read(box, "mDead");
            value["alpha"] = Read(box, "mAlpha");
            value["selected"] = Read(box, "mSelectedItem");
            if (value["selected"] == null) value["selected"] = Read(box, "mSelected");
            return value;
        }

        private static ArrayList PauseItemsSnapshot(object menu)
        {
            ArrayList result = new ArrayList();
            IList source = Read(menu, "mMenuItems") as IList;
            object selected = Read(menu, "mSelectedItem");
            if (source == null) return result;
            for (int i = 0; i < source.Count; ++i)
            {
                object item = source[i];
                if (item == null) continue;
                Hashtable snapshot = new Hashtable(StringComparer.Ordinal);
                snapshot["index"] = i;
                snapshot["type"] = NativeTypeName(item);
                snapshot["enabled"] = Read(item, "Enabled");
                snapshot["selected"] = selected is int && (int)selected == i;
                snapshot["text_id"] = Read(item, "TextID");
                snapshot["tag"] = Read(item, "Tag");
                result.Add(snapshot);
            }
            return result;
        }

        private static Hashtable DialogInputAction(Hashtable parameters)
        {
            string direction = RequiredChoice(parameters, "direction", "up", "down", "left", "right", "confirm", "back");
            RequireInputOwnership();
            object dialogs = ExistingNativeSingleton(NativeDialogManagerTypeName);
            if (dialogs == null)
                throw new SemanticException("action_rejected", "Native dialog manager is unavailable");
            bool messagebox = RequiredNativeFlag(dialogs, "MessageBoxActive", "messagebox state");
            bool holdoff = RequiredNativeFlag(dialogs, "HoldoffInput", "dialog holdoff");
            if (holdoff && (!messagebox || direction != "back"))
                throw new SemanticException("action_rejected", "Native dialog input is in its holdoff period");
            object controller;
            string route;
            string nativeMethod;
            if (messagebox)
            {
                ICollection boxes = Read(dialogs, "mMessageBoxes") as ICollection;
                if (boxes == null || boxes.Count == 0)
                    throw new SemanticException("action_rejected", "Native messagebox stack is empty");
                controller = ResolveMenuController();
                route = "messagebox";
                if (direction == "confirm") nativeMethod = "ControllerSelect";
                else if (direction == "back") nativeMethod = "ControllerEsc";
                else nativeMethod = "ControllerMove";
            }
            else
            {
                PlayState state = RequireUiPlayState();
                if (direction != "confirm")
                    throw new SemanticException("action_rejected", "Story dialogs accept only confirm");
                if (state.IsPaused)
                    throw new SemanticException("action_rejected", "Pause menu owns dialog input");
                if (state.IsInCutscene)
                    throw new SemanticException("action_rejected", "Cutscene owns story dialog input");
                controller = FindDialogInteractor(dialogs);
                if (controller == null || !DialogCanAdvance(dialogs, controller))
                    throw new SemanticException("action_rejected", "No native dialog is awaiting this controller");
                route = "story";
                nativeMethod = "Advance";
            }
            if (nativeMethod == "ControllerMove") InvokeNative(dialogs, nativeMethod, controller, MenuDirection(direction));
            else if (nativeMethod == "Advance") DialogAdvance(dialogs, controller);
            else InvokeNative(dialogs, nativeMethod, controller);
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["accepted"] = true;
            result["direction"] = direction;
            result["route"] = route;
            result["native_method"] = nativeMethod;
            result["controller"] = NativeTypeName(controller);
            result["messagebox_active"] = Read(dialogs, "MessageBoxActive");
            result["dialog_active"] = Read(dialogs, "IsDialogActive");
            return result;
        }

        private static Hashtable PauseInputAction(Hashtable parameters)
        {
            string direction = RequiredChoice(parameters, "direction", "toggle", "select", "back", "up", "down", "left", "right");
            PlayState state = RequireUiPlayState();
            object dialogs = ExistingNativeSingleton(NativeDialogManagerTypeName);
            if (dialogs != null && RequiredNativeFlag(dialogs, "MessageBoxActive", "messagebox state"))
                throw new SemanticException("action_rejected", "Messagebox owns native UI input");
            Type menuType = NativeType(NativeInGameMenuTypeName);
            object controller;
            string nativeMethod;
            bool pausedBefore = state.IsPaused;
            if (direction == "toggle")
            {
                controller = state.IsPaused ? ReadStaticMember(menuType, "sController") : ResolveMenuController();
                if (controller == null)
                    throw new SemanticException("action_rejected", "No native pause controller is available");
                InvokeMenuNative(state, "TogglePause", controller);
                nativeMethod = "PlayState.TogglePause";
            }
            else
            {
                controller = ReadStaticMember(menuType, "sController");
                string reason = PauseNavigationReason(state, dialogs, controller);
                if (reason != null) throw new SemanticException("action_rejected", reason);
                object currentMenu = ReadStaticMember(menuType, "CurrentMenu");
                if (direction == "select" && !PauseSelectionEnabled(currentMenu))
                    throw new SemanticException("action_rejected", "Pause menu has no valid enabled selection");
                if (direction != "select" && direction != "back" && !PauseHasEnabledItem(currentMenu))
                    throw new SemanticException("action_rejected", "Pause menu has no enabled item to navigate");
                nativeMethod = direction == "select" ? "ControllerSelect" : direction == "back" ? "ControllerBack" : "ControllerMove";
                if (nativeMethod == "ControllerMove") InvokeStaticNative(menuType, nativeMethod, controller, MenuDirection(direction));
                else InvokeStaticNative(menuType, nativeMethod, controller);
            }
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            result["accepted"] = true;
            result["direction"] = direction;
            result["native_method"] = nativeMethod;
            result["controller"] = NativeTypeName(controller);
            result["paused_before"] = pausedBefore;
            result["paused"] = state.IsPaused;
            result["pause_visible"] = ReadStaticMember(menuType, "Visible");
            return result;
        }

        private static Hashtable SkipCutsceneAction()
        {
            RequireInputOwnership();
            object manager = ExistingNativeSingleton("Magicka.GameLogic.GameStates.GameStateManager");
            object menuState = manager == null ? null : Read(manager, "CurrentState");
            object intro = null;
            if (IsNativeType(menuState, NativeMenuStateTypeName))
            {
                object tome = NativeSingleton(NativeTomeTypeName, "Instance");
                object currentMenu = Read(tome, "CurrentMenu");
                if (IsNativeType(currentMenu, NativeIntroMenuTypeName))
                {
                    if (!NativeNetworkOffline())
                        throw new SemanticException("action_rejected", "Semantic UI actions are available only offline");
                    MenuContext context = RequireMenuContext("confirm");
                    if (!ReferenceEquals(context.MenuState, menuState) ||
                        !ReferenceEquals(context.CurrentMenu, currentMenu))
                        throw new SemanticException("action_rejected", "Native intro changed before skip");
                    if (context.MessageboxActive)
                        throw new SemanticException("action_rejected", "Messagebox owns native UI input");
                    bool? finishing = MenuFlag(currentMenu, "mFinish");
                    if (!finishing.HasValue || finishing.Value)
                        throw new SemanticException("action_rejected", "Native intro is already finishing");
                    InvokeMenuNative(context.Tome, "ControllerA", context.Controller);
                    intro = currentMenu;
                }
            }

            Hashtable result = new Hashtable(StringComparer.Ordinal);
            if (intro != null)
            {
                result["accepted"] = true;
                result["native_method"] = "ControllerA";
                result["route"] = "intro";
                result["current_menu"] = NativeTypeName(intro);
                result["finishing"] = Read(intro, "mFinish");
                return result;
            }

            PlayState state = RequireUiPlayState();
            object dialogs = ExistingNativeSingleton(NativeDialogManagerTypeName);
            if (dialogs != null && RequiredNativeFlag(dialogs, "MessageBoxActive", "messagebox state"))
                throw new SemanticException("action_rejected", "Messagebox owns native UI input");
            if (!state.IsInCutscene)
                throw new SemanticException("action_rejected", "skip_cutscene requires an active native cutscene");
            if (state.IsPaused)
                throw new SemanticException("action_rejected", "Pause menu owns native UI input");
            if (Read(state, "mCutsceneSkipped") is bool && (bool)Read(state, "mCutsceneSkipped"))
                throw new SemanticException("action_rejected", "Native cutscene is already skipped");
            bool tipBefore = Read(state, "mShowCutsceneSkipTip") is bool && (bool)Read(state, "mShowCutsceneSkipTip");
            state.SkipCutscene();
            if (!tipBefore) state.SkipCutscene();
            bool skipped = Read(state, "mCutsceneSkipped") is bool && (bool)Read(state, "mCutsceneSkipped");
            result["accepted"] = skipped;
            if (!skipped)
                throw new SemanticException("action_not_applied", "Native cutscene skip did not complete");
            result["native_method"] = "SkipCutscene";
            result["tip_before"] = tipBefore;
            result["tip_after"] = Read(state, "mShowCutsceneSkipTip");
            result["skipped"] = Read(state, "mCutsceneSkipped");
            result["cutscene"] = state.IsInCutscene;
            return result;
        }

        private static PlayState RequireUiPlayState()
        {
            RequireInputOwnership();
            PlayState state = CurrentPlayState();
            if (state == null) throw new SemanticException("action_rejected", "Native PlayState is required");
            if (!NativeNetworkOffline())
                throw new SemanticException("action_rejected", "Semantic UI actions are available only offline");
            if (!state.Initialized)
                throw new SemanticException("action_rejected", "Native PlayState is not initialized");
            return state;
        }

        private static object FindDialogInteractor(object dialogs)
        {
            Array active = Read(dialogs, "mActiveInteracts") as Array;
            if (active == null) return null;
            for (int i = 0; i < active.Length; ++i)
            {
                object interact = active.GetValue(i);
                object controller = Read(interact, "Interactor");
                if (controller != null && DialogCanAdvance(dialogs, controller))
                    return controller;
            }
            return null;
        }

        private static bool DialogCanAdvance(object dialogs, object controller)
        {
            Type controllerType = NativeType("Magicka.GameLogic.Controls.Controller");
            MethodInfo method = dialogs.GetType().GetMethod("CanAdvance",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new Type[] { controllerType }, null);
            if (method == null)
                throw new SemanticException("action_rejected", "Native CanAdvance(Controller) is unavailable");
            return (bool)method.Invoke(dialogs, new object[] { controller });
        }

        private static void DialogAdvance(object dialogs, object controller)
        {
            Type controllerType = NativeType("Magicka.GameLogic.Controls.Controller");
            MethodInfo method = dialogs.GetType().GetMethod("Advance",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new Type[] { controllerType }, null);
            if (method == null)
                throw new SemanticException("action_rejected", "Native Advance(Controller) is unavailable");
            method.Invoke(dialogs, new object[] { controller });
        }

        private static string PauseNavigationReason(PlayState state, object dialogs, object controller)
        {
            if (dialogs != null && RequiredNativeFlag(dialogs, "MessageBoxActive", "messagebox state"))
                return "Messagebox owns native UI input";
            if (!state.IsPaused) return "Native game is not paused";
            Type menuType = NativeType(NativeInGameMenuTypeName);
            if (!(ReadStaticMember(menuType, "sBackgroundVisible") is bool) ||
                !(bool)ReadStaticMember(menuType, "sBackgroundVisible"))
                return "Pause menu background is not visible";
            ICollection stack = ReadStaticMember(menuType, "sMenuStack") as ICollection;
            if (stack == null || stack.Count == 0) return "Pause menu stack is empty";
            object owner = ReadStaticMember(menuType, "sController");
            if (controller == null || owner == null || !object.ReferenceEquals(owner, controller))
                return "Controller does not own the native pause menu";
            object current = ReadStaticMember(menuType, "CurrentMenu");
            if (current == null || !(Read(current, "mVisible") is bool) || !(bool)Read(current, "mVisible"))
                return "Pause menu top page is not visible";
            return null;
        }

        private static bool PauseSelectionEnabled(object menu)
        {
            object selected = Read(menu, "mSelectedItem");
            IList items = Read(menu, "mMenuItems") as IList;
            if (!(selected is int) || items == null) return false;
            int index = (int)selected;
            return index >= 0 && index < items.Count && Read(items[index], "Enabled") is bool && (bool)Read(items[index], "Enabled");
        }

        private static bool PauseHasEnabledItem(object menu)
        {
            IList items = Read(menu, "mMenuItems") as IList;
            if (items == null) return false;
            for (int i = 0; i < items.Count; ++i)
                if (Read(items[i], "Enabled") is bool && (bool)Read(items[i], "Enabled")) return true;
            return false;
        }

        private static bool RequiredNativeFlag(object target, string name, string description)
        {
            bool? value = MenuFlag(target, name);
            if (!value.HasValue) throw new SemanticException("action_rejected", "Native " + description + " is unavailable");
            return value.Value;
        }

        private static string NativeKeyboardInputReason()
        {
            Game game = Game.Instance;
            if (game == null) return "Native game window is unavailable";
            if (!game.Focused) return "Native game window is not focused";
            Player player = Player.Local;
            if (player == null) return null;
            object controller = Read(player, "Controller");
            if (controller == null || !IsNativeType(controller, NativeKeyboardMouseControllerTypeName))
                return null;
            Type type = controller.GetType();
            const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags instanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo catchField = type.GetField("mCatchKeyActive", staticFlags);
            if (catchField == null || type.GetField("AnyKeyPress", instanceFlags) == null ||
                type.GetField("mLastKeyboardState", instanceFlags) == null ||
                type.GetField("mLastMouseState", instanceFlags) == null)
                return "Native keyboard input capture state is unavailable";
            object catchValue = catchField.GetValue(null);
            if (!(catchValue is bool)) return "Native keyboard input capture state is unavailable";
            if ((bool)catchValue) return "Native keyboard key capture owns input";
            object keyHandler = type.GetField("AnyKeyPress", instanceFlags).GetValue(controller);
            if (keyHandler == null) return null;
            object previousKeyboardValue = Read(controller, "mLastKeyboardState");
            object previousMouseValue = Read(controller, "mLastMouseState");
            if (!(previousKeyboardValue is Microsoft.Xna.Framework.Input.KeyboardState) ||
                !(previousMouseValue is Microsoft.Xna.Framework.Input.MouseState))
                return "Native keyboard input snapshot is unavailable";
            Microsoft.Xna.Framework.Input.KeyboardState keyboard = game.KeyboardState;
            Microsoft.Xna.Framework.Input.KeyboardState previousKeyboard =
                (Microsoft.Xna.Framework.Input.KeyboardState)previousKeyboardValue;
            if (!keyboard.Equals(previousKeyboard) && keyboard.GetPressedKeys().Length > 0)
                return "Native AnyKeyPress handler owns input";
            Microsoft.Xna.Framework.Input.MouseState mouse = game.MouseState;
            Microsoft.Xna.Framework.Input.MouseState previousMouse =
                (Microsoft.Xna.Framework.Input.MouseState)previousMouseValue;
            if (mouse.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed ||
                mouse.MiddleButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed ||
                mouse.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed ||
                mouse.XButton1 == Microsoft.Xna.Framework.Input.ButtonState.Pressed ||
                mouse.XButton2 == Microsoft.Xna.Framework.Input.ButtonState.Pressed ||
                mouse.ScrollWheelValue != previousMouse.ScrollWheelValue)
                return "Native AnyKeyPress handler owns input";
            return null;
        }

        private static string InputOwnershipReason()
        {
            if (!NativeNetworkOffline())
                return "Semantic UI actions are available only offline";
            GameStateManager manager = ExistingNativeSingleton("Magicka.GameLogic.GameStates.GameStateManager") as GameStateManager;
            if (manager == null)
                return "Native game state manager is unavailable";
            object current = manager.CurrentState;
            string keyboardReason = NativeKeyboardInputReason();
            if (keyboardReason != null) return keyboardReason;
            object login = ExistingNativeSingletonField(NativePdxLoginTypeName, "sSingelton");
            if (login != null && RequiredNativeFlag(login, "Visible", "Pdx login visibility"))
                return "Pdx login owns native input";
            object widget = ExistingNativeSingletonField(NativePdxWidgetTypeName, "sSingelton");
            if (widget != null && RequiredNativeFlag(widget, "Visible", "Pdx widget visibility"))
                return "Pdx widget owns native input";
            if (IsNativeType(current, NativeCompanyStateTypeName))
                return "Company screen owns native input";
            object persistent = Read(manager, "PersistentState");
            if (!IsNativeType(persistent, NativePersistentStateTypeName))
                return "Native persistent input state is unavailable";
            bool? isolated = InvokeNative(persistent, "IsolateControls") as bool?;
            if (!isolated.HasValue) return "Native persistent control ownership is unavailable";
            return isolated.Value ? "Persistent game UI owns native input" : null;
        }

        private static void RequireInputOwnership()
        {
            string reason = InputOwnershipReason();
            if (reason != null) throw new SemanticException("action_rejected", reason);
        }

        private static object ExistingNativeSingletonField(string typeName, string fieldName)
        {
            Type type = NativeType(typeName);
            FieldInfo field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null)
                throw new SemanticException("action_rejected", "Native singleton field is unavailable: " + typeName + "." + fieldName);
            return field.GetValue(null);
        }

        private static bool NativeNetworkOffline()
        {
            Type managerType = NativeType("Magicka.Network.NetworkManager");
            object manager = ReadStaticMember(managerType, "sSingelton");
            object state = Read(manager, "State");
            if (state == null) return false;
            Type stateType = NativeType("Magicka.Network.NetworkState");
            return object.Equals(state, Enum.Parse(stateType, "Offline", true));
        }

        private static object ExistingNativeSingleton(string typeName)
        {
            return ReadStaticMember(NativeType(typeName), "mSingelton");
        }

        private static object ReadStaticMember(Type type, string name)
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo field = type.GetField(name, flags);
            if (field != null) return field.GetValue(null);
            PropertyInfo property = type.GetProperty(name, flags);
            return property == null ? null : property.GetValue(null, null);
        }

        private static object InvokeStaticNative(Type type, string method, params object[] args)
        {
            MethodInfo info = type.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            int count = args == null ? 0 : args.Length;
            if (info == null || info.GetParameters().Length != count)
                throw new SemanticException("action_rejected", "Native static method is unavailable: " + type.FullName + "." + method);
            try { return info.Invoke(null, args); }
            catch (TargetInvocationException error)
            {
                Exception detail = error.InnerException ?? error;
                throw new SemanticException("action_rejected", "Native " + method + " failed: " + SafeMessage(detail));
            }
        }

        private static bool IsNativeType(object value, string fullName)
        {
            return value != null && value.GetType().FullName == fullName;
        }

        private static string NativeTypeName(object value)
        {
            return value == null ? null : value.GetType().FullName;
        }

        private static string SceneKey()
        {
            GameStateManager manager = GameStateManager.Instance;
            object current = manager == null ? null : manager.CurrentState;
            if (current == null) return "<none>";
            PlayState state = current as PlayState;
            if (state == null) return current.GetType().FullName;
            object level = state.Level;
            object scene = level == null ? null : (object)state.Level.CurrentScene;
            return current.GetType().FullName + "|" + (level == null ? "<none>" : state.Level.Name) +
                "|" + (scene == null ? "<none>" : state.Level.CurrentScene.Name) + "|" +
                (scene == null ? "<none>" : Convert.ToString(state.Level.CurrentScene.ID, CultureInfo.InvariantCulture));
        }

        private static Hashtable SceneEventValue()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            GameStateManager manager = GameStateManager.Instance;
            object current = manager == null ? null : manager.CurrentState;
            PlayState state = current as PlayState;
            value["state"] = current == null ? null : current.GetType().FullName;
            value["level"] = state == null || state.Level == null ? null : state.Level.Name;
            value["scene"] = state == null || state.Level == null || state.Level.CurrentScene == null ?
                null : state.Level.CurrentScene.Name;
            value["scene_id"] = state == null || state.Level == null || state.Level.CurrentScene == null ?
                null : (object)state.Level.CurrentScene.ID;
            return value;
        }

        private static string RequestedAction(Hashtable parameters)
        {
            object value = parameters == null ? null : parameters["type"];
            return value as string;
        }

        private static int QueueCount(Avatar avatar)
        {
            return avatar.SpellQueue == null ? 0 : avatar.SpellQueue.Count;
        }

        private static bool CastButton(object avatar, string type)
        {
            object enumType = Enum.Parse(typeof(Game).Assembly.GetType("Magicka.GameLogic.Spells.CastType", true), type, true);
            return (bool)InvokeNative(avatar, "CastButton", enumType);
        }

        private static object InvokeNative(object target, string method, params object[] args)
        {
            if (target == null)
                throw new SemanticException("action_rejected", "Native avatar is unavailable for " + method);
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            int count = args == null ? 0 : args.Length;
            if (info == null || info.GetParameters().Length != count)
                throw new SemanticException("action_rejected", "Native method is unavailable: " +
                    target.GetType().FullName + "." + method + "()");
            try { return info.Invoke(target, args); }
            catch (TargetInvocationException error)
            {
                Exception detail = error.InnerException ?? error;
                throw new SemanticException("action_rejected", "Native " + method + " failed: " + SafeMessage(detail));
            }
        }

        private static object GetMember(object target, string name)
        {
            if (target == null) return null;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(name, flags);
                if (field != null) return field.GetValue(target);
                PropertyInfo property = type.GetProperty(name, flags);
                if (property != null && property.GetIndexParameters().Length == 0 &&
                    property.GetGetMethod(true) != null)
                    return property.GetValue(target, null);
                type = type.BaseType;
            }
            return null;
        }

        private static object Read(object target, string name)
        {
            return GetMember(target, name);
        }

        private static Hashtable Vector(Vector3 vector)
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["x"] = vector.X; value["y"] = vector.Y; value["z"] = vector.Z;
            return value;
        }

        private static object VectorLike(object value)
        {
            if (value == null) return null;
            return value is Vector3 ? Vector((Vector3)value) : null;
        }

        private static string StringValue(Hashtable value, string key, string fallback)
        {
            object item = value[key];
            if (item == null) return fallback;
            if (!(item is string)) throw new SemanticException("invalid_params", key + " must be a string");
            return (string)item;
        }

        private static bool RequiredBool(Hashtable value, string key)
        {
            object item = value[key];
            if (!(item is bool)) throw new SemanticException("invalid_params", key + " must be boolean");
            return (bool)item;
        }

        private static float RequiredNumber(Hashtable value, string key, float min, float max)
        {
            object item = value[key];
            if (!(item is long) && !(item is double))
                throw new SemanticException("invalid_params", key + " must be a finite number");
            double number = Convert.ToDouble(item, CultureInfo.InvariantCulture);
            if (double.IsNaN(number) || double.IsInfinity(number) || number < min || number > max)
                throw new SemanticException("invalid_params", key + " is outside [" + min + ", " + max + "]");
            return (float)number;
        }

        private static int RequiredInt(Hashtable value, string key, int min, int max)
        {
            object item = value[key];
            if (!(item is long) || (long)item < min || (long)item > max)
                throw new SemanticException("invalid_params", key + " must be an integer in [" + min + ", " + max + "]");
            return (int)(long)item;
        }

        private static string RequiredChoice(Hashtable value, string key, params string[] choices)
        {
            string selected = StringValue(value, key, null);
            if (selected == null) throw new SemanticException("invalid_params", key + " is required");
            foreach (string choice in choices)
                if (string.Equals(selected, choice, StringComparison.Ordinal)) return selected;
            throw new SemanticException("invalid_params", "Unsupported " + key + ": " + selected);
        }

        private static string[] RequiredElements(Hashtable value)
        {
            object item = value["elements"];
            if (!(item is ArrayList)) throw new SemanticException("invalid_params", "elements must be an array");
            ArrayList source = (ArrayList)item;
            if (source.Count == 0 || source.Count > NativeSpellQueueCapacity)
                throw new SemanticException("invalid_params", "elements must contain 1..5 entries");
            string[] result = new string[source.Count];
            string[] allowed = new string[] { "earth", "water", "cold", "fire", "lightning", "arcane", "life", "shield" };
            for (int i = 0; i < source.Count; ++i)
            {
                if (!(source[i] is string)) throw new SemanticException("invalid_params", "Element must be a string");
                result[i] = (string)source[i];
                bool found = false;
                foreach (string candidate in allowed) if (result[i] == candidate) found = true;
                if (!found) throw new SemanticException("invalid_params", "Unsupported element: " + result[i]);
            }
            return result;
        }

        private static string Capitalize(string value)
        {
            return char.ToUpperInvariant(value[0]) + value.Substring(1);
        }

        private string HandshakePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, HandshakeName); }
        }

        private void WriteHandshake()
        {
            Hashtable value = new Hashtable(StringComparer.Ordinal);
            value["protocol"] = SemanticProtocol.Protocol;
            value["pid"] = Process.GetCurrentProcess().Id;
            value["pipe"] = pipeName;
            value["token"] = token;
            value["executable"] = executable;
            value["started_utc"] = startedUtc.ToString("o", CultureInfo.InvariantCulture);
            File.WriteAllText(HandshakePath, SemanticProtocol.Serialize(value) + Environment.NewLine, StrictUtf8);
        }

        private void DeleteHandshake()
        {
            try
            {
                // Do not remove a newer process's handshake after an unlikely
                // overlapping preview/process lifetime.
                string path = HandshakePath;
                if (!File.Exists(path)) return;
                string json = File.ReadAllText(path);
                Hashtable current = SemanticProtocol.Parse(json) as Hashtable;
                if (current != null && current["pipe"] is string && (string)current["pipe"] == pipeName)
                    File.Delete(path);
            }
            catch { }
        }

        private void OnProcessExit(object sender, EventArgs args)
        {
            NamedPipeServerStream pipe;
            lock (sync)
            {
                stoppingListener = true;
                pipe = activePipe;
                activePipe = null;
                Monitor.PulseAll(sync);
            }
            // Closing the active channel unblocks the listener's Read/Wait.
            // ProcessExit must never Join or Abort the listener thread.
            if (pipe != null) { try { pipe.Dispose(); } catch { } }
            DeleteHandshake();
        }
    }

    internal sealed class SemanticException : Exception
    {
        internal readonly string Code;
        internal SemanticException(string code, string message) : base(message) { Code = code; }
    }
}
