package com.namu.remotenow

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.provider.Settings
import android.widget.ProgressBar
import android.widget.Toast
import androidx.core.content.FileProvider
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.net.HttpURLConnection
import java.net.URL
import kotlin.concurrent.thread

/**
 * 앱 자체 업데이트: GitHub 릴리스(kgy9948/RemoteNow)의 RemoteNow-<버전>.apk 를 받아 Android 설치 프로그램에 넘긴다.
 * 릴리스 목록은 사이트의 releases.json(3시간 안에 만든 것) → GitHub API → releases/latest 주소 순서로 (API 시간당 한도 아끼기).
 * 같은 인증서로 서명한 APK 만 설치되므로 (Android 가 확인) 다른 사람이 만든 APK 로 바뀌지 않는다.
 */
object Updater {
    private const val REPO = "kgy9948/FarHand"
    private const val DAY = 24L * 60 * 60 * 1000
    private const val UA = "FarHand-Android-Updater"

    class Release(val version: String, val notes: String, val asset: String, val size: Long, val sha: String = "")

    private fun sp(c: Context) = c.getSharedPreferences("update", Context.MODE_PRIVATE)
    fun auto(c: Context) = sp(c).getBoolean("auto", true)
    fun setAuto(c: Context, on: Boolean) = sp(c).edit().putBoolean("auto", on).apply()
    fun current(c: Context): String = try { c.packageManager.getPackageInfo(c.packageName, 0).versionName ?: "0" } catch (_: Exception) { "0" }

    /** 켜져 있으면 하루 한 번 조용히 확인하고, 새 버전이 있을 때만 묻는다 */
    fun autoCheck(a: Activity) {
        if (!auto(a)) return
        if (System.currentTimeMillis() - sp(a).getLong("last", 0) < DAY) return
        sp(a).edit().putLong("last", System.currentTimeMillis()).apply()
        check(a) { r, _ -> if (r != null && !a.isFinishing && r.version != sp(a).getString("skipped", "")) offer(a, r, true) }
    }

    /** 지금 확인 (결과는 UI 스레드에서). 새 버전이 없으면 r = null */
    fun check(a: Activity, done: (Release?, String?) -> Unit) = thread(name = "update") {
        var r: Release? = null; var err: String? = null
        try { r = newest() } catch (e: Exception) { err = e.message ?: e.toString() }
        val cur = current(a)
        a.runOnUiThread { done(r?.takeIf { newer(it.version, cur) }, err) }
    }

    private fun newest(): Release? {
        val arr = releases()
        var best: Release? = null
        for (i in 0 until arr.length()) {
            val o = arr.getJSONObject(i)
            if (o.optBoolean("draft") || o.optBoolean("prerelease")) continue
            val ver = versionOf(o.optString("tag_name"))
            if (ver.isEmpty()) continue
            val assets = o.optJSONArray("assets") ?: continue
            val pick = (0 until assets.length()).map { assets.getJSONObject(it) }.firstOrNull { it.optString("name").matches(Regex("FarHand-[\\d.]+\\.apk")) } ?: continue
            if (best != null && !newer(ver, best.version)) continue
            best = Release(ver, o.optString("body"), pick.optString("browser_download_url"), pick.optLong("size"), pick.optString("digest").removePrefix("sha256:").lowercase().takeIf { it.length == 64 }.orEmpty())
        }
        return best
    }

    private fun get(url: String, accept: String? = null): HttpURLConnection = (URL(url).openConnection() as HttpURLConnection).apply {
        setRequestProperty("User-Agent", UA); accept?.let { setRequestProperty("Accept", it) }
        connectTimeout = 10000; readTimeout = 15000
    }

    private fun releases(): JSONArray {
        try {
            val c = get("https://kgy9948.github.io/releases.json")
            if (c.responseCode == 200) {
                val all = JSONObject(c.inputStream.bufferedReader().use { it.readText() })
                val age = System.currentTimeMillis() / 1000 - all.optLong("generated")
                val arr = all.optJSONObject("repos")?.optJSONArray("FarHand")
                if (age in 0 until 3 * 3600 && arr != null && arr.length() > 0) return arr
            }
        } catch (_: Exception) { }
        var code = 0
        try {
            val c = get("https://api.github.com/repos/$REPO/releases?per_page=10", "application/vnd.github+json")
            code = c.responseCode
            if (code == 200) return JSONArray(c.inputStream.bufferedReader().use { it.readText() })
        } catch (_: Exception) { }
        // 릴리스 페이지 주소 넘김은 API 한도가 없다 (파일 이름은 RemoteNow-<버전>.apk 로 정해져 있음)
        val c = get("https://github.com/$REPO/releases/latest").apply { instanceFollowRedirects = false }
        val loc = c.getHeaderField("Location")
        if (loc == null || !loc.contains("/releases/tag/")) throw Exception("GitHub $code")
        val tag = loc.substringAfterLast('/')
        val name = "FarHand-${versionOf(tag)}.apk"
        val asset = JSONObject().put("name", name).put("size", 0).put("browser_download_url", "https://github.com/$REPO/releases/download/$tag/$name")
        return JSONArray().put(JSONObject().put("tag_name", tag).put("assets", JSONArray().put(asset)))
    }

    /** "v1.2.3" → "1.2.3", 숫자가 아니면 "" */
    fun versionOf(tag: String): String { val t = tag.removePrefix("v").substringBefore('-'); return if (t.matches(Regex("\\d+(\\.\\d+)*"))) t else "" }

    /** a 가 b 보다 높은 버전이면 true */
    fun newer(a: String, b: String): Boolean {
        val x = versionOf(a).split('.'); val y = versionOf(b).split('.')
        if (x[0].isEmpty()) return false
        if (y[0].isEmpty()) return true
        for (i in 0 until maxOf(x.size, y.size)) {
            val p = x.getOrNull(i)?.toIntOrNull() ?: 0; val q = y.getOrNull(i)?.toIntOrNull() ?: 0
            if (p != q) return p > q
        }
        return false
    }

    fun offer(a: Activity, r: Release, allowSkip: Boolean) {
        var notes = r.notes.replace(Regex("\\*\\*|`|^#+ ", RegexOption.MULTILINE), "")
        if (notes.length > 900) notes = notes.take(900) + "…"
        val b = AlertDialog.Builder(a).setTitle(a.getString(R.string.upd_available, r.version))
            .setMessage(a.getString(R.string.upd_from, current(a), String.format(java.util.Locale.US, "%.1f MB", r.size / 1048576f)) + "\n\n" + notes)
            .setPositiveButton(R.string.upd_install) { _, _ -> download(a, r) }
            .setNegativeButton(R.string.upd_later, null)
        if (allowSkip) b.setNeutralButton(R.string.upd_skip) { _, _ -> sp(a).edit().putString("skipped", r.version).apply() }
        b.show()
    }

    private fun download(a: Activity, r: Release) {
        if (!a.packageManager.canRequestPackageInstalls()) {
            Toast.makeText(a, R.string.upd_need_install, Toast.LENGTH_LONG).show()
            try { a.startActivity(Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + a.packageName))) } catch (_: Exception) { }
            return
        }
        AfterUpdate.ask(a)
        val bar = ProgressBar(a, null, android.R.attr.progressBarStyleHorizontal).apply {
            max = 1000; val p = (20 * a.resources.displayMetrics.density).toInt(); setPadding(p, p, p, p)
        }
        val cancel = java.util.concurrent.atomic.AtomicBoolean(false)
        val dlg = AlertDialog.Builder(a).setTitle(a.getString(R.string.upd_downloading, r.version)).setView(bar).setCancelable(false)
            .setNegativeButton(R.string.cancel) { _, _ -> cancel.set(true) }.show()
        thread(name = "update-dl") {
            val dir = File(a.cacheDir, "update").apply { mkdirs(); listFiles()?.forEach { it.delete() } }
            val out = File(dir, "FarHand-${r.version}.apk")
            var err: String? = null
            try {
                val c = get(r.asset).apply { instanceFollowRedirects = true; readTimeout = 30000 }
                val total = if (c.contentLengthLong > 0) c.contentLengthLong else r.size
                c.inputStream.use { inp ->
                    out.outputStream().use { os ->
                        val buf = ByteArray(64 * 1024); var got = 0L
                        while (true) {
                            val n = inp.read(buf); if (n <= 0) break
                            if (cancel.get()) throw Exception("cancelled")
                            os.write(buf, 0, n); got += n
                            if (total > 0) { val p = (got * 1000 / total).toInt(); a.runOnUiThread { bar.progress = p } }
                        }
                    }
                }
                val expect = if (r.size > 0) r.size else total
                if (expect > 0 && out.length() != expect) throw Exception(a.getString(R.string.upd_size))
                if (r.sha.isNotEmpty()) {
                    val md = java.security.MessageDigest.getInstance("SHA-256"); out.inputStream().use { s -> val b = ByteArray(1 shl 16); while (true) { val n = s.read(b); if (n <= 0) break; md.update(b, 0, n) } }
                    if (md.digest().joinToString("") { "%02x".format(it) } != r.sha) { out.delete(); throw Exception(a.getString(R.string.upd_size)) }
                }
            } catch (e: Exception) { err = e.message ?: e.toString() }
            a.runOnUiThread {
                try { dlg.dismiss() } catch (_: Exception) { }
                if (cancel.get()) return@runOnUiThread
                if (err != null) { Toast.makeText(a, a.getString(R.string.upd_failed, err), Toast.LENGTH_LONG).show(); return@runOnUiThread }
                try {
                    val uri = FileProvider.getUriForFile(a, a.packageName + ".fileprovider", out)
                    AfterUpdate.mark(a)
                    a.startActivity(Intent(Intent.ACTION_VIEW).setDataAndType(uri, "application/vnd.android.package-archive")
                        .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK))
                } catch (e: Exception) { Toast.makeText(a, a.getString(R.string.upd_failed, e.message), Toast.LENGTH_LONG).show() }
            }
        }
    }
}
