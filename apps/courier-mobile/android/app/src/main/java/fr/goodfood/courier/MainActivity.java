package fr.goodfood.courier;

import android.os.Bundle;
import android.view.WindowManager;
import androidx.activity.EdgeToEdge;
import com.getcapacitor.BridgeActivity;

public class MainActivity extends BridgeActivity {

    @Override
    public void onCreate(Bundle savedInstanceState) {
        // Le thème de lancement donne une barre de titre à partir d'Android 12 : le quitter avant de préparer la fenêtre.
        setTheme(R.style.AppTheme_NoActionBar);
        // La page va jusqu'aux bords de l'écran sur toutes les versions d'Android ; styles.css laisse la place des barres.
        EdgeToEdge.enable(this);
        super.onCreate(savedInstanceState);
        // Écran éteint, Android arrête l'appli, et le client ne verrait plus le livreur.
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }
}
