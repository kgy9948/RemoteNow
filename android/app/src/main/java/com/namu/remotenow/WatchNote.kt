package com.namu.remotenow

import android.app.Activity
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build

/** 지켜보기 알림: PC 화면의 지켜보던 곳이 바뀌거나 멈추면. 허용하지 않아도 원격 화면의 안내와 진동은 그대로 나온다 */
object WatchNote {
    private const val ID = 7401
    private const val CHANNEL = "watch"
    @Volatile private var last = 0L

    fun ask(a: Activity) {
        val p = a.getSharedPreferences("watch_note", Context.MODE_PRIVATE)
        if (Build.VERSION.SDK_INT < 33 || p.getBoolean("asked", false) || a.checkSelfPermission("android.permission.POST_NOTIFICATIONS") == PackageManager.PERMISSION_GRANTED) return
        p.edit().putBoolean("asked", true).apply()
        runCatching { a.requestPermissions(arrayOf("android.permission.POST_NOTIFICATIONS"), ID) }
    }

    fun show(c: Context, text: String) {
        val now = System.currentTimeMillis(); if (now - last < 3000) return
        last = now
        val n = c.getSystemService(NotificationManager::class.java) ?: return
        if (!n.areNotificationsEnabled()) return
        n.createNotificationChannel(NotificationChannel(CHANNEL, c.getString(R.string.watch_channel), NotificationManager.IMPORTANCE_HIGH))
        val open = c.packageManager.getLaunchIntentForPackage(c.packageName)?.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK) ?: return   // 열려 있던 원격 화면으로
        val go = PendingIntent.getActivity(c, ID, open, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        runCatching {
            n.notify(ID, Notification.Builder(c, CHANNEL).setSmallIcon(R.drawable.ic_launcher_mono).setContentTitle(c.getString(R.string.watch_title))
                .setContentText(text.take(120)).setContentIntent(go).setAutoCancel(true).build())
        }
    }
    fun seen(c: Context) { c.getSystemService(NotificationManager::class.java)?.cancel(ID) }
}
