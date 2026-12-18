package com.namu.remotenow

import android.Manifest
import android.app.Activity
import android.content.Context
import android.content.pm.PackageManager
import android.net.wifi.WifiManager
import android.provider.Settings
import android.util.Log

/**
 * 🧪 실험실 (2차) — 원격 조작 품질을 위해 Android 를 잠시 바꾸는 기능.
 *  · lab.noAnim      원격 화면이 보이는 동안 시스템 애니메이션 배율 3개를 0 으로 (Settings.Global, WRITE_SECURE_SETTINGS 필요).
 *                    바꾸기 전 값을 prefs 에 먼저 저장하고, 화면을 떠나면 · 끄면 · '모두 되돌리기' · 다음 실행 때 정확히 되돌린다.
 *  · lab.wifiLowLatency  원격 화면이 보이는 동안 Wi-Fi 저지연 잠금 (시스템 값은 그대로, 앱이 끝나면 Android 가 풂)
 *  · lab.maxRefresh  원격 화면을 이 화면의 최고 주사율로 (이 앱 창에만)
 */
object Labs {
    const val NO_ANIM = "lab.noAnim"
    const val WIFI = "lab.wifiLowLatency"
    const val REFRESH = "lab.maxRefresh"
    val ANIM_KEYS = arrayOf(Settings.Global.WINDOW_ANIMATION_SCALE, Settings.Global.TRANSITION_ANIMATION_SCALE, Settings.Global.ANIMATOR_DURATION_SCALE)
    const val GRANT_CMD = "adb shell pm grant com.namu.remotenow android.permission.WRITE_SECURE_SETTINGS"
    private const val NULL = "\u0000null"

    private fun backup(c: Context) = c.getSharedPreferences("labs_backup", Context.MODE_PRIVATE)

    fun canWriteSecure(c: Context) = c.checkSelfPermission(Manifest.permission.WRITE_SECURE_SETTINGS) == PackageManager.PERMISSION_GRANTED

    /** 지금 바뀌어 있는(백업이 있는) 값이 있는지 */
    fun changed(c: Context) = backup(c).all.isNotEmpty()

    /** 원격 화면이 보일 때: 애니메이션 끄기 (원래 값은 이미 백업이 있으면 덮어쓰지 않음 → 강제 종료 뒤에도 진짜 원래 값 유지) */
    fun animOff(c: Context) {
        if (!Hosts.lab(c, NO_ANIM) || !canWriteSecure(c)) return
        val cr = c.contentResolver
        val b = backup(c)
        try {
            if (b.all.isEmpty()) {
                val e = b.edit()
                ANIM_KEYS.forEach { k -> e.putString(k, Settings.Global.getString(cr, k) ?: NULL) }
                if (!e.commit()) return   // 저장을 못 했으면 바꾸지 않음
            }
            ANIM_KEYS.forEach { Settings.Global.putFloat(cr, it, 0f) }
        } catch (e: Exception) { Log.w("RemoteNow", "animOff", e); restore(c) }
    }

    /** 바꿔 둔 값을 원래대로 (백업이 없으면 아무 일 없음) */
    fun restore(c: Context): Boolean {
        val b = backup(c)
        val saved = b.all
        if (saved.isEmpty()) return true
        if (!canWriteSecure(c)) return false
        return try {
            saved.forEach { (k, v) -> if (k in ANIM_KEYS) Settings.Global.putString(c.contentResolver, k, (v as? String)?.takeIf { it != NULL }) }
            b.edit().clear().commit()
            true
        } catch (e: Exception) { Log.w("RemoteNow", "restore", e); false }
    }

    /** 실험실 › 모두 되돌리기: 실험 기능을 전부 끄고 바꿔 둔 값을 원래대로 */
    fun revertAll(c: Context): Boolean {
        listOf("lab.volumeKeys", NO_ANIM, WIFI, REFRESH).forEach { Hosts.setLab(c, it, false) }
        return restore(c)
    }

    /** Wi-Fi 저지연 잠금 (원격 화면이 보이는 동안만) */
    fun wifiLock(c: Context): WifiManager.WifiLock? {
        if (!Hosts.lab(c, WIFI)) return null
        return try {
            val wm = c.applicationContext.getSystemService(Context.WIFI_SERVICE) as WifiManager
            wm.createWifiLock(WifiManager.WIFI_MODE_FULL_LOW_LATENCY, "RemoteNow:remote").apply { setReferenceCounted(false); acquire() }
        } catch (e: Exception) { Log.w("RemoteNow", "wifiLock", e); null }
    }

    /** 이 창만 화면의 최고 주사율로 (해상도는 그대로) */
    fun maxRefresh(a: Activity) {
        if (!Hosts.lab(a, REFRESH)) return
        try {
            val d = a.display ?: return
            val cur = d.mode
            val best = d.supportedModes.filter { it.physicalWidth == cur.physicalWidth && it.physicalHeight == cur.physicalHeight }.maxByOrNull { it.refreshRate } ?: return
            a.window.attributes = a.window.attributes.apply { preferredDisplayModeId = best.modeId }
        } catch (e: Exception) { Log.w("RemoteNow", "maxRefresh", e) }
    }
}
