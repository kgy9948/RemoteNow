package com.namu.remotenow

import android.app.Activity
import android.app.AlertDialog
import android.content.Intent
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Bundle
import android.text.InputType
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.CheckBox
import android.widget.EditText
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import kotlin.concurrent.thread

/** PC 목록 · 찾기 · 주소 추가. PC 를 누르면 원격 화면(ViewerActivity) */
class MainActivity : Activity() {
    private lateinit var list: LinearLayout
    private lateinit var foundBox: LinearLayout
    private val fg = Color.rgb(236, 238, 242)
    private val sub = Color.rgb(150, 156, 170)
    private val card = Color.rgb(30, 33, 40)
    private val accent = Color.rgb(162, 134, 228)

    private fun dp(v: Int) = TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v.toFloat(), resources.displayMetrics).toInt()
    private fun bg(c: Int, r: Int = 14) = GradientDrawable().apply { setColor(c); cornerRadius = dp(r).toFloat() }
    private fun text(s: String, size: Float = 15f, color: Int = fg, bold: Boolean = false) = TextView(this).apply {
        text = s; textSize = size; setTextColor(color); if (bold) typeface = Typeface.DEFAULT_BOLD
    }
    private fun button(s: String, primary: Boolean = false, onClick: () -> Unit) = Button(this).apply {
        text = s; isAllCaps = false; setTextColor(if (primary) Color.rgb(16, 17, 20) else fg); background = bg(if (primary) accent else card, 12)
        setPadding(dp(16), dp(10), dp(16), dp(10)); setOnClickListener { onClick() }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState); AfterUpdate.seen(this)
        val root = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(20), dp(28), dp(20), dp(24)) }
        val head = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
        head.addView(ImageView(this).apply { setImageResource(R.mipmap.ic_launcher) }, LinearLayout.LayoutParams(dp(52), dp(52)))
        head.addView(text(getString(R.string.title), 26f, bold = true).apply { setPadding(dp(12), 0, 0, 0) })
        root.addView(head)
        root.addView(text(getString(R.string.subtitle), 14f, sub).apply { setPadding(0, dp(10), 0, dp(18)) })

        val actions = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        actions.addView(button(getString(R.string.find), true) { find() }, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f).apply { marginEnd = dp(8) })
        actions.addView(button(getString(R.string.add)) { addDialog() }, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))
        root.addView(actions)
        foundBox = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(0, dp(8), 0, 0) }
        root.addView(foundBox)
        root.addView(text(getString(R.string.saved), 16f, bold = true).apply { setPadding(0, dp(22), 0, dp(8)) })
        list = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        root.addView(list)
        root.addView(text(getString(R.string.long_hint), 12f, sub).apply { setPadding(0, dp(2), 0, 0) })
        root.addView(text("🧪 " + getString(R.string.labs), 14f, accent).apply { setPadding(0, dp(22), 0, 0); setOnClickListener { labs() } })
        // 앱 업데이트: 직접 확인 · 하루 한 번 자동 확인 (켜기/끄기)
        root.addView(text(getString(R.string.upd_check, Updater.current(this)), 14f, accent).apply { setPadding(0, dp(18), 0, 0); setOnClickListener { checkUpdate() } })
        root.addView(CheckBox(this).apply {
            text = getString(R.string.upd_auto); setTextColor(sub); isChecked = Updater.auto(this@MainActivity)
            setOnCheckedChangeListener { _, on -> Updater.setAuto(this@MainActivity, on) }
        })
        root.addView(CheckBox(this).apply {
            text = getString(R.string.upd_reopen); setTextColor(sub); isChecked = AfterUpdate.on(this@MainActivity)
            setOnCheckedChangeListener { _, on -> AfterUpdate.setOn(this@MainActivity, on) }
        })
        root.addView(CheckBox(this).apply {
            text = getString(R.string.boot_anim); setTextColor(sub); isChecked = NowBoot.wanted(this@MainActivity)
            setOnCheckedChangeListener { _, on -> NowBoot.setWanted(this@MainActivity, on) }
        })
        root.addView(text(getString(R.string.ai_note), 12f, sub).apply { setPadding(0, dp(28), 0, dp(6)) })
        root.addView(text(getString(R.string.get_host), 13f, accent).apply {
            setOnClickListener { startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://kgy9948.github.io/FarHand/"))) }
        })
        setContentView(ScrollView(this).apply { addView(root); isFillViewport = true })
        NowBoot.play(this, savedInstanceState, true)   // 이 앱은 항상 어두운 화면
        Labs.restore(this)   // 🧪 앱이 강제로 끝나 되돌리지 못한 값이 있으면 원래대로
        Updater.autoCheck(this)
    }

    private fun checkUpdate() {
        Toast.makeText(this, R.string.upd_checking, Toast.LENGTH_SHORT).show()
        Updater.check(this) { r, err ->
            when {
                r != null -> Updater.offer(this, r, false)
                err != null -> Toast.makeText(this, getString(R.string.upd_failed, err), Toast.LENGTH_LONG).show()
                else -> Toast.makeText(this, getString(R.string.upd_latest, Updater.current(this)), Toast.LENGTH_LONG).show()
            }
        }
    }

    override fun onResume() { super.onResume(); refresh(); askSetup() }
    /** 처음 안내는 부팅 애니메이션이 끝난 뒤에 */
    private fun askSetup() { if (isFinishing || !needSetup()) return; if (NowBoot.showing) window.decorView.postDelayed({ askSetup() }, 100) else firstRun() }
    private fun needSetup() = getSharedPreferences("app", MODE_PRIVATE).getInt("setup", 0) < 2

    /** 처음 설정 (처음 켤 때 · 새 기능이 생긴 업데이트 뒤 한 번): PC 추가 방법 · P2P · 켜지면 바로 연결 · 업데이트 확인 */
    private fun firstRun() {
        getSharedPreferences("app", MODE_PRIVATE).edit().putInt("setup", 2).apply()
        val box = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(22), dp(10), dp(22), 0) }
        box.addView(text(getString(R.string.setup_body), 14f))
        val upd = CheckBox(this).apply { text = getString(R.string.setup_update); isChecked = Updater.auto(this@MainActivity) }
        box.addView(upd)
        AlertDialog.Builder(this).setTitle(R.string.setup_title).setView(ScrollView(this).apply { addView(box) })
            .setPositiveButton(R.string.setup_add) { _, _ -> Updater.setAuto(this, upd.isChecked); addDialog() }
            .setNegativeButton(R.string.close) { _, _ -> Updater.setAuto(this, upd.isChecked) }.show()
    }

    private fun refresh() {
        list.removeAllViews()
        val hosts = Hosts.load(this)
        if (hosts.isEmpty()) list.addView(text(getString(R.string.none_saved), 14f, sub))
        hosts.forEach { h -> list.addView(row(h.name.ifBlank { h.addr }, (if (h.addr.startsWith("p2p:")) getString(R.string.p2p_only) else h.addr) + (if (h.p2p.isNotBlank() && !h.addr.startsWith("p2p:")) " · P2P" else "") + if (h.mac.isNotBlank()) " · " + getString(R.string.wake_ok) else "", { open(h) }, { options(h) })) }
    }

    private fun row(title: String, detail: String, onClick: () -> Unit, onLong: (() -> Unit)?): View {
        val r = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL; background = bg(card); setPadding(dp(16), dp(14), dp(16), dp(14))
            isClickable = true; setOnClickListener { onClick() }
            if (onLong != null) setOnLongClickListener { onLong(); true }
        }
        r.addView(text(title, 16f, bold = true))
        r.addView(text(detail, 13f, sub))
        return r.also { it.layoutParams = LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply { bottomMargin = dp(8) } }
    }

    private fun launch(h: Host, p2p: String?) = startActivity(Intent(this, ViewerActivity::class.java).putExtra("addr", h.addr).putExtra("name", h.name).apply { if (p2p != null) putExtra("p2p", p2p) })

    /** 같은 Wi-Fi 에서 닿으면 그대로, 아니면 저장해 둔 P2P 코드로 (밖에서도 포트포워딩 없이) */
    private fun open(h: Host) {
        if (h.addr.startsWith("p2p:")) return launch(h, h.p2p)
        if (h.p2p.isBlank()) return launch(h, null)
        val hp = Hosts.normalize(h.addr)
        val host = hp.substringBeforeLast(':').trim('[', ']'); val port = hp.substringAfterLast(':').toIntOrNull() ?: 48300
        thread {
            val up = try { java.net.Socket().use { it.connect(java.net.InetSocketAddress(host, port), 1200); true } } catch (_: Exception) { false }
            runOnUiThread { if (!up) Toast.makeText(this, R.string.p2p_via, Toast.LENGTH_SHORT).show(); launch(h, if (up) null else h.p2p) }
        }
    }

    /** PC 길게 누르기: 깨우기 (Wake-on-LAN, 한 번 연결해서 MAC 을 알고 있을 때) · 지우기 */
    private fun options(h: Host) {
        val items = mutableListOf<Pair<String, () -> Unit>>()
        if (h.mac.isNotBlank()) items.add(getString(R.string.wake) to { wake(h) })
        items.add(getString(R.string.wait_on) to { waitOn(h) })
        items.add(getString(R.string.remove) to { remove(h) })
        AlertDialog.Builder(this).setTitle(h.name.ifBlank { h.addr })
            .setItems(items.map { it.first }.toTypedArray()) { _, i -> items[i].second() }
            .setNegativeButton(R.string.cancel, null).show()
    }

    private fun wake(h: Host) = thread {
        val n = try { Hosts.wake(h.mac, h.addr) } catch (_: Exception) { 0 }
        runOnUiThread {
            if (n > 0) waitOn(h) else Toast.makeText(this, getString(R.string.wake_fail), Toast.LENGTH_LONG).show()
        }
    }

    /** PC 가 켜지기를 기다렸다가(부팅 → 로그인 화면에서 RemoteNow 가 뜨면) 바로 연결. 3초마다 최대 6분 */
    private fun waitOn(h: Host) {
        var stop = false
        val name = h.name.ifBlank { h.addr }
        val msg = text(getString(R.string.wait_msg, name), 14f).apply { setPadding(dp(22), dp(14), dp(22), dp(4)) }
        val dlg = AlertDialog.Builder(this).setTitle(R.string.wait_title).setView(msg)
            .setNegativeButton(R.string.cancel) { _, _ -> stop = true }.setOnCancelListener { stop = true }.show()
        val hp = Hosts.normalize(h.addr)
        val host = hp.substringBeforeLast(':').trim('[', ']'); val port = hp.substringAfterLast(':').toIntOrNull() ?: 48300
        thread {
            val t0 = System.currentTimeMillis()
            while (!stop && System.currentTimeMillis() - t0 < 6 * 60_000) {
                val up = try { java.net.Socket().use { it.connect(java.net.InetSocketAddress(host, port), 1500); true } } catch (_: Exception) { false }
                if (up) { runOnUiThread { if (!stop) { stop = true; dlg.dismiss(); Toast.makeText(this, getString(R.string.wait_up, name), Toast.LENGTH_SHORT).show(); open(h) } }; return@thread }
                val s = (System.currentTimeMillis() - t0) / 1000
                runOnUiThread { msg.text = getString(R.string.wait_msg, name) + "\n" + getString(R.string.wait_elapsed, s) }
                Thread.sleep(3000)
            }
            runOnUiThread { if (!stop) { dlg.dismiss(); Toast.makeText(this, getString(R.string.wait_timeout, name), Toast.LENGTH_LONG).show() } }
        }
    }

    /** 🧪 실험실: 기본 꺼짐, 맨 위에 경고. ⚙ = Android 설정을 잠시 바꾸는 기능 (켤 때 경고 창) */
    private fun labs() {
        val box = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(22), dp(10), dp(22), 0) }
        box.addView(text(getString(R.string.labs_warn), 13f, Color.rgb(255, 180, 60)).apply { setPadding(0, 0, 0, dp(10)) })
        data class L(val key: String, val title: Int, val desc: Int, val warn: Int? = null)
        val items = listOf(
            L("lab.volumeKeys", R.string.lab_volume, R.string.lab_volume_desc),
            L(Labs.REFRESH, R.string.lab_refresh, R.string.lab_refresh_desc),
            L(Labs.WIFI, R.string.lab_wifi, R.string.lab_wifi_desc, R.string.lab_wifi_warn),
            L(Labs.NO_ANIM, R.string.lab_anim, R.string.lab_anim_desc, R.string.lab_anim_warn),
        )
        items.forEach { l ->
            val cb = CheckBox(this).apply { text = "🧪 " + getString(l.title) + if (l.warn != null) "  ⚙" else ""; isChecked = Hosts.lab(this@MainActivity, l.key) }
            var quiet = false   // 코드로 바꿀 때는 무시
            cb.setOnCheckedChangeListener { v, on ->
                if (quiet) return@setOnCheckedChangeListener
                if (!on) { Hosts.setLab(this, l.key, false); if (l.key == Labs.NO_ANIM) Labs.restore(this); return@setOnCheckedChangeListener }
                if (l.warn == null) { Hosts.setLab(this, l.key, true); return@setOnCheckedChangeListener }
                quiet = true; v.isChecked = false; quiet = false   // 경고에서 '이해했고 켭니다' 를 눌러야 켬
                if (l.key == Labs.NO_ANIM && !Labs.canWriteSecure(this)) { grantHelp(); return@setOnCheckedChangeListener }
                AlertDialog.Builder(this).setTitle("⚠ " + getString(l.title)).setMessage(l.warn).setCancelable(false)
                    .setPositiveButton(R.string.lab_agree) { _, _ -> Hosts.setLab(this, l.key, true); quiet = true; v.isChecked = true; quiet = false }
                    .setNegativeButton(R.string.cancel, null).show()
            }
            box.addView(cb)
            box.addView(text(getString(l.desc), 13f, sub).apply { setPadding(dp(32), 0, 0, dp(8)) })
        }
        box.addView(text(getString(R.string.lab_system_note), 12f, sub).apply { setPadding(0, dp(4), 0, dp(4)) })
        AlertDialog.Builder(this).setTitle("🧪 " + getString(R.string.labs)).setView(ScrollView(this).apply { addView(box) })
            .setNeutralButton(R.string.lab_revert) { _, _ ->
                val ok = Labs.revertAll(this)
                Toast.makeText(this, if (ok) R.string.lab_reverted else R.string.lab_revert_fail, Toast.LENGTH_LONG).show()
            }
            .setPositiveButton(R.string.close, null).show()
    }

    /** 애니메이션 끄기에 필요한 권한(WRITE_SECURE_SETTINGS)은 PC 에서 adb 로만 줄 수 있음 → 방법 안내 · 명령 복사 */
    private fun grantHelp() {
        AlertDialog.Builder(this).setTitle(R.string.lab_anim).setMessage(getString(R.string.lab_grant_help, Labs.GRANT_CMD))
            .setPositiveButton(R.string.lab_copy) { _, _ ->
                (getSystemService(CLIPBOARD_SERVICE) as android.content.ClipboardManager).setPrimaryClip(android.content.ClipData.newPlainText("adb", Labs.GRANT_CMD))
            }
            .setNegativeButton(R.string.close, null).show()
    }

    private fun remove(h: Host) {
        AlertDialog.Builder(this).setMessage(getString(R.string.remove_q, h.name.ifBlank { h.addr }))
            .setPositiveButton(R.string.remove) { _, _ -> Hosts.save(this, Hosts.load(this).filter { it.addr != h.addr }); refresh() }
            .setNegativeButton(R.string.cancel, null).show()
    }

    private fun find() {
        foundBox.removeAllViews()
        foundBox.addView(text(getString(R.string.finding), 14f, sub))
        thread {
            val found = try { Hosts.discover() } catch (_: Exception) { emptyList() }
            runOnUiThread {
                foundBox.removeAllViews()
                if (found.isEmpty()) foundBox.addView(text(getString(R.string.found_none), 14f, sub))
                // 검색 응답(UDP)은 누구나 보낼 수 있으니 지문은 저장하지 않는다 → 처음 연결할 때 확인
                found.forEach { h -> foundBox.addView(row(h.name, h.addr, { Hosts.upsert(this, h.copy(fp = "")); open(h) }, null)) }
            }
        }
    }

    private fun addDialog() {
        val box = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(20), dp(8), dp(20), 0) }
        val addr = EditText(this).apply { hint = getString(R.string.add_hint); inputType = InputType.TYPE_TEXT_VARIATION_URI; isSingleLine = true }
        val name = EditText(this).apply { hint = getString(R.string.name_hint); isSingleLine = true }
        box.addView(addr); box.addView(name)
        AlertDialog.Builder(this).setTitle(R.string.add).setView(box)
            .setPositiveButton(R.string.ok) { _, _ ->
                val code = Hosts.p2pCodeOf(addr.text.toString())
                if (code != null) { Hosts.upsert(this, Host("p2p:" + code.substringBefore('.'), name.text.toString().trim().ifBlank { "P2P PC" }, "", "", code)); refresh(); return@setPositiveButton }
                val a = Hosts.normalize(addr.text.toString())
                if (a.isNotEmpty()) { Hosts.upsert(this, Host(a, name.text.toString().trim(), "")); refresh() }
            }
            .setNegativeButton(R.string.cancel, null).show()
    }
}
