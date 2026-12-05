package com.lightsaber.volumekey;

import android.view.KeyEvent;
import com.unity3d.player.UnityPlayer;
import com.unity3d.player.UnityPlayerActivity;

// Перехват кнопок громкости для Lightsaber: гасим системный слайдер/звук (return true) и шлём
// направление в Unity через UnitySendMessage. Цель — GameObject "AndroidVolumeKeyBridge"
// (Assets/GameResources/Scripts/Network/AndroidVolumeKeyBridge.cs), живёт в Init и переживает
// смену сцен, поэтому имя стабильно независимо от того, спавнился ли уже сетевой игрок.
public class VolumeKeyActivity extends UnityPlayerActivity
{
    private static final String TARGET_OBJECT = "AndroidVolumeKeyBridge";
    private static final String TARGET_METHOD = "OnVolumeKeyPressed";

    @Override
    public boolean dispatchKeyEvent(KeyEvent event)
    {
        // repeatCount == 0 — только первое нажатие, автоповтор при зажатии пока не обрабатываем
        // (в бэклоге).
        if (event.getAction() == KeyEvent.ACTION_DOWN && event.getRepeatCount() == 0)
        {
            if (event.getKeyCode() == KeyEvent.KEYCODE_VOLUME_UP)
            {
                UnityPlayer.UnitySendMessage(TARGET_OBJECT, TARGET_METHOD, "up");
                return true;
            }

            if (event.getKeyCode() == KeyEvent.KEYCODE_VOLUME_DOWN)
            {
                UnityPlayer.UnitySendMessage(TARGET_OBJECT, TARGET_METHOD, "down");
                return true;
            }
        }

        return super.dispatchKeyEvent(event);
    }
}
