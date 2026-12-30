using System;
using System.Collections.Generic;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Media;
using Android.Media.Session;
using Android.OS;
using Android.Service.Notification;

namespace Aureola;

/// El que sabe que suena. Android lo mantiene vivo mientras tenga el permiso de notificaciones; de ellas solo mira las sesiones de musica, nunca los mensajes.
[Service(Name = "app.aureola.movil.Vigia", Label = "Aureola", Permission = "android.permission.BIND_NOTIFICATION_LISTENER_SERVICE", Exported = true), IntentFilter(new[] { "android.service.notification.NotificationListenerService" })]
public sealed class Vigia : NotificationListenerService
{
    public static Vigia? Yo; MediaSessionManager? sm; ComponentName? nombre; Oreja? oreja; Avisos? avisos; readonly Dictionary<MediaSession.Token, (MediaController C, Llamada L)> van = new(); readonly Dictionary<MediaSession.Token, long> empezo = new(); Handler? h; bool pendiente;
    /// Apps que ponen sesiones de sonido pero no son de musica. Con «Solo apps de musica» no se les hace caso.
    static readonly HashSet<string> NoSon = new() { "com.google.android.youtube", "com.netflix.mediaclient", "com.zhiliaoapp.musically", "com.ss.android.ugc.trill", "com.instagram.android", "com.facebook.katana", "com.facebook.orca", "com.whatsapp", "com.whatsapp.w4b", "org.telegram.messenger", "tv.twitch.android.app", "com.amazon.avod.thirdpartyclient", "com.disney.disneyplus", "com.wbd.stream", "com.twitter.android", "com.snapchat.android", "com.discord", "org.videolan.vlc.video", "com.google.android.apps.messaging", "com.google.android.apps.photos" };
    public static bool HayPermiso { get { var c = global::Android.App.Application.Context; string s = Android.Provider.Settings.Secure.GetString(c.ContentResolver, "enabled_notification_listeners") ?? ""; return s.Contains(c.PackageName + "/"); } } public static bool Vivo => Yo != null;
    public static void Pide() { if (Yo == null && HayPermiso && Build.VERSION.SdkInt >= BuildVersionCodes.N) try { RequestRebind(new ComponentName(global::Android.App.Application.Context, "app.aureola.movil.Vigia")); } catch (Exception e) { Diario.Apuntar("rebind", e); } }

    public override void OnListenerConnected()
    {
        base.OnListenerConnected(); Yo = this; h = new Handler(Looper.MainLooper!); nombre = new ComponentName(this, "app.aureola.movil.Vigia"); sm = (MediaSessionManager)GetSystemService(MediaSessionService)!; enganchado = false; Engancha(0);
        if (avisos == null) { avisos = new Avisos(); var f = new IntentFilter(); foreach (var a in new[] { Intent.ActionScreenOn, Intent.ActionScreenOff, Intent.ActionUserPresent, Intent.ActionPowerConnected, Intent.ActionPowerDisconnected, Intent.ActionBatteryLow, Intent.ActionBatteryOkay, PowerManager.ActionPowerSaveModeChanged }) f.AddAction(a); RegisterReceiver(avisos, f); } Estado.Mirar(); LuzEncima.Revisa();
    }
    /// Recien dado el permiso, Android conecta a Vigia un momento antes de dejarle ver las sesiones de musica: se insiste hasta que deja.
    bool enganchado; void Engancha(int vez)
    {
        if (Yo != this || enganchado || sm == null) return; Oreja? o = null; try { o = new Oreja(this); sm.AddOnActiveSessionsChangedListener(o, nombre, h); Sesiones(sm.GetActiveSessions(nombre)); oreja = o; enganchado = true; if (vez > 0) Diario.Apuntar("sesiones: al intento " + (vez + 1)); }
        catch (Exception e) { if (vez == 0) Diario.Apuntar("sesiones", e); try { if (o != null) sm.RemoveOnActiveSessionsChangedListener(o); } catch (Exception) { } if (vez < 40) h?.PostDelayed(() => Engancha(vez + 1), vez < 12 ? 400 : 4000); }
    }
    /// Por si algo quedo a medias: al abrir la app y al encender la pantalla.
    public static void Repasa() { var y = Yo; if (y == null) Pide(); else y.h?.Post(() => { if (!y.enganchado) y.Engancha(39); else y.Mira(); }); }
    public override void OnListenerDisconnected() { Suelta(); base.OnListenerDisconnected(); } public override void OnDestroy() { Suelta(); base.OnDestroy(); }
    void Suelta() { if (Yo != this) return; Yo = null; if (avisos != null) { try { UnregisterReceiver(avisos); } catch (Java.Lang.IllegalArgumentException) { } avisos = null; } try { if (oreja != null) sm?.RemoveOnActiveSessionsChangedListener(oreja); } catch (Exception) { } oreja = null; foreach (var (_, x) in van) x.C.UnregisterCallback(x.L); van.Clear(); Musica.Mando = null; Musica.Poner(null, null); LuzEncima.Revisa(); }
    public override void OnConfigurationChanged(Android.Content.Res.Configuration? c) { base.OnConfigurationChanged(c); LuzEncima.Gira(); }
    public override void OnNotificationPosted(StatusBarNotification? sbn) { } public override void OnNotificationRemoved(StatusBarNotification? sbn) { }

    void Sesiones(IList<MediaController>? l)
    {
        l ??= Array.Empty<MediaController>(); var hay = l.Select(x => x.SessionToken!).ToHashSet(); foreach (var k in van.Keys.Where(k => !hay.Contains(k)).ToList()) { van[k].C.UnregisterCallback(van[k].L); van.Remove(k); empezo.Remove(k); }
        foreach (var c in l) { var k = c.SessionToken!; if (van.ContainsKey(k)) continue; var q = new Llamada(this); van[k] = (c, q); c.RegisterCallback(q, h); } Mira();
    }
    /// Los avisos llegan a rafagas: se juntan y se mira una vez.
    void Pronto() { if (pendiente) return; pendiente = true; h?.PostDelayed(() => { pendiente = false; Mira(); }, 60); } public static void MiraYa() { var y = Yo; y?.h?.Post(() => y.Mira()); }
    void Mira()
    {
        try
        {
            if (Yo != this) return; MediaController? mejor = null; int nota = -1; long desde = 0; foreach (var (k, (c, _)) in van)
            {
                var m = c.Metadata; string t = m?.GetString(MediaMetadata.MetadataKeyTitle) ?? m?.GetString(MediaMetadata.MetadataKeyDisplayTitle) ?? "", pq = c.PackageName ?? ""; if (string.IsNullOrWhiteSpace(t) || pq == PackageName) continue; if (Ajustes.SoloMusica && (NoSon.Contains(pq) || c.GetPlaybackInfo()?.AudioAttributes?.ContentType == AudioContentType.Movie)) continue;
                bool to = Suena(c.PlaybackState); if (!to) empezo.Remove(k); else if (!empezo.ContainsKey(k)) empezo[k] = SystemClock.ElapsedRealtime(); empezo.TryGetValue(k, out long em); int n = (to ? 8 : 0) + (string.IsNullOrEmpty(Artista(m)) ? 0 : 2) + (Musica.Mando?.SessionToken?.Equals(k) == true ? 1 : 0); if (n > nota || n == nota && em > desde) { nota = n; desde = em; mejor = c; } // a igualdad, la ultima que empezo a sonar
            }
            Musica.Mando = mejor; if (mejor == null) { Musica.Poner(null, null); Cambia(); return; } var md = mejor.Metadata!; var es = mejor.PlaybackState; var (ti, ar, de) = Musica.Limpiar(md.GetString(MediaMetadata.MetadataKeyTitle) ?? md.GetString(MediaMetadata.MetadataKeyDisplayTitle) ?? "", Artista(md)); double dur = md.GetLong(MediaMetadata.MetadataKeyDuration) / 1000.0; var x = new Cancion { Paquete = mejor.PackageName ?? "", App = Nombre(mejor.PackageName), Titulo = ti, Artista = ar, ArtistaDeducido = de, Duracion = dur > 0 && dur < 86400 ? dur : 0, Sonando = Suena(es), Vel = es is { PlaybackSpeed: > 0.05f } ? es.PlaybackSpeed : 1, PuedeIr = es != null && (es.Actions & PlaybackState.ActionSeekTo) != 0 };
            if (es != null) { x.Pos = Math.Max(0, es.Position) / 1000.0; x.PosEn = es.LastPositionUpdateTime > 0 ? es.LastPositionUpdateTime : SystemClock.ElapsedRealtime(); } Musica.Poner(x, () => Portada(md, x.Paquete)); Cambia();
        }
        catch (Exception e) { Diario.Apuntar("mirar", e); }
    }
    void Cambia() { PantallaMusica.Musica_(); LuzEncima.Revisa(); }
    static bool Suena(PlaybackState? s) => s?.State is PlaybackStateCode.Playing or PlaybackStateCode.Buffering or PlaybackStateCode.FastForwarding; static string? Artista(MediaMetadata? m) => m == null ? null : m.GetString(MediaMetadata.MetadataKeyArtist) is { Length: > 0 } a ? a : m.GetString(MediaMetadata.MetadataKeyAlbumArtist) is { Length: > 0 } b ? b : m.GetString(MediaMetadata.MetadataKeyDisplaySubtitle);
    readonly Dictionary<string, string> nombres = new(); string Nombre(string? p) { if (p == null) return ""; if (nombres.TryGetValue(p, out var n)) return n; try { n = PackageManager!.GetApplicationLabel(PackageManager.GetApplicationInfo(p, 0)!).ToString() ?? p; } catch (Exception) { n = p.Split('.')[^1]; n = char.ToUpperInvariant(n[0]) + n[1..]; } return nombres[p] = n; }
    Bitmap? Portada(MediaMetadata m, string paquete)
    {
        foreach (var k in new[] { MediaMetadata.MetadataKeyAlbumArt, MediaMetadata.MetadataKeyArt, MediaMetadata.MetadataKeyDisplayIcon }) if (m.GetBitmap(k) is { IsRecycled: false, Width: > 40 } b) return b;
        foreach (var k in new[] { MediaMetadata.MetadataKeyAlbumArtUri, MediaMetadata.MetadataKeyArtUri, MediaMetadata.MetadataKeyDisplayIconUri }) if (m.GetString(k) is { Length: > 0 } u && u.StartsWith("content:")) try { using var s = ContentResolver!.OpenInputStream(global::Android.Net.Uri.Parse(u)!); if (s != null && BitmapFactory.DecodeStream(s) is { } b) return b; } catch (Exception) { }
        try { foreach (var n in GetActiveNotifications() ?? Array.Empty<StatusBarNotification>()) if (n.PackageName == paquete && n.Notification?.Extras?.ContainsKey(Notification.ExtraMediaSession) == true && n.Notification.GetLargeIcon()?.LoadDrawable(this) is Android.Graphics.Drawables.BitmapDrawable d) return d.Bitmap; } catch (Exception) { } return null;
    }

    sealed class Oreja : Java.Lang.Object, MediaSessionManager.IOnActiveSessionsChangedListener { readonly Vigia v; public Oreja(Vigia v) => this.v = v; public void OnActiveSessionsChanged(IList<MediaController>? l) => v.Sesiones(l); }
    sealed class Llamada : MediaController.Callback { readonly Vigia v; public Llamada(Vigia v) => this.v = v; public override void OnPlaybackStateChanged(PlaybackState? s) => v.Pronto(); public override void OnMetadataChanged(MediaMetadata? m) => v.Pronto(); public override void OnSessionDestroyed() => v.Pronto(); }
    /// La pantalla que se enciende y se apaga, el cargador, la bateria.
    sealed class Avisos : BroadcastReceiver
    {
        public override void OnReceive(Context? c, Intent? i)
        {
            try { switch (i?.Action) { case Intent.ActionScreenOff: Estado.Encendida = false; PantallaMusica.SeApaga(); break; case Intent.ActionScreenOn: Estado.Encendida = true; Estado.Mirar(); Musica.Reintenta(); Repasa(); PantallaMusica.SeEnciende(); break; case Intent.ActionUserPresent: PantallaMusica.Desbloqueado(); break; default: Estado.Mirar(); if (i?.Action == Intent.ActionPowerConnected) Estado.Cargando = true; if (i?.Action == Intent.ActionPowerDisconnected) Estado.Cargando = false; PantallaMusica.Musica_(); break; } LuzEncima.Revisa(); } catch (Exception e) { Diario.Apuntar("aviso", e); }
        }
    }
}
