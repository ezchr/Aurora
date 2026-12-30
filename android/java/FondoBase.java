package app.aureola.movil;

import android.app.WallpaperColors;
import android.graphics.Color;
import android.service.wallpaper.WallpaperService;
import android.view.SurfaceHolder;

/** El motor del fondo vivo tiene que ser una clase interna de Java: .NET no sabe envolverla. Aqui solo se reparten los avisos; todo lo demas esta en src/Fondo.cs. */
public abstract class FondoBase extends WallpaperService {
    public abstract void alCrear(int id, boolean vista);
    public abstract void alVer(int id, boolean si);
    public abstract void alCambiar(int id, SurfaceHolder h, int an, int al);
    public abstract void alQuitar(int id);
    public abstract void alMorir(int id);
    private static int siguiente = 1;

    @Override public Engine onCreateEngine() { return new Motor(); }

    private final class Motor extends Engine {
        final int id = siguiente++;
        @Override public void onCreate(SurfaceHolder h) { super.onCreate(h); alCrear(id, isPreview()); }
        @Override public void onVisibilityChanged(boolean v) { super.onVisibilityChanged(v); alVer(id, v); }
        @Override public void onSurfaceChanged(SurfaceHolder h, int f, int an, int al) { super.onSurfaceChanged(h, f, an, al); alCambiar(id, h, an, al); }
        @Override public void onSurfaceDestroyed(SurfaceHolder h) { alQuitar(id); super.onSurfaceDestroyed(h); }
        @Override public void onDestroy() { alMorir(id); super.onDestroy(); }
        @Override public WallpaperColors onComputeColors() { return new WallpaperColors(Color.valueOf(0xFF181428), Color.valueOf(0xFF7C80FF), Color.valueOf(0xFFFF5D8F)); }
    }
}
