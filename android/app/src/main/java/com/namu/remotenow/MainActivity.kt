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
    private val accent = Color.rgb(46, 139, 255)

    private fun dp(v: Int) = TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v.toFloat(), resources.displayMetrics).toInt()
    private fun bg(c: Int, r: Int = 14) = GradientDrawable().apply { setColor(c); cornerRadius = dp(r).toFloat() }
    private fun text(s: String, size: Float = 15f, color: Int = fg, bold: Boolean = false) = TextView(this).apply {
        text = s; textSize = size; setTextColor(color); if (bold) typeface = Typeface.DEFAULT_BOLD
    }
    private fun button(s: String, primary: Boolean = false, onClick: () -> Unit) = Button(this).apply {
        text = s; isAllCaps = false; setTextColor(if (primary) Color.WHITE else fg); background = bg(if (primary) accent else card, 12)
        setPadding(dp(16), dp(10), dp(16), dp(10)); setOnClickListener { onClick() }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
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
        root.addView(text(getString(R.string.ai_note), 12f, sub).apply { setPadding(0, dp(28), 0, dp(6)) })
        root.addView(text(getString(R.string.get_host), 13f, accent).apply {
            setOnClickListener { startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://kgy9948.github.io/RemoteNow/"))) }
        })
        setContentView(ScrollView(this).apply { addView(root); isFillViewport = true })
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

    override fun onResume() { super.onResume(); refresh() }

    private fun refresh() {
        list.removeAllViews()
        val hosts = Hosts.load(this)
        if (hosts.isEmpty()) list.addView(text(getString(R.string.none_saved), 14f, sub))
        hosts.forEach { h -> list.addView(row(h.name.ifBlank { h.addr }, h.addr + if (h.mac.isNotBlank()) " · " + getString(R.string.wake_ok) else "", { open(h) }, { options(h) })) }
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

    private fun open(h: Host) = startActivity(Intent(this, ViewerActivity::class.java).putExtra("addr", h.addr).putExtra("name", h.name))

    /** PC 길게 누르기: 깨우기 (Wake-on-LAN, 한 번 연결해서 MAC 을 알고 있을 때) · 지우기 */
    private fun options(h: Host) {
        val items = mutableListOf<Pair<String, () -> Unit>>()
        if (h.mac.isNotBlank()) items.add(getString(R.string.wake) to { wake(h) })
        items.add(getString(R.string.remove) to { remove(h) })
        AlertDialog.Builder(this).setTitle(h.name.ifBlank { h.addr })
            .setItems(items.map { it.first }.toTypedArray()) { _, i -> items[i].second() }
            .setNegativeButton(R.string.cancel, null).show()
    }

    private fun wake(h: Host) = thread {
        val n = try { Hosts.wake(h.mac, h.addr) } catch (_: Exception) { 0 }
        runOnUiThread { Toast.makeText(this, if (n > 0) getString(R.string.wake_sent, h.name.ifBlank { h.addr }) else getString(R.string.wake_fail), Toast.LENGTH_LONG).show() }
    }

    /** 🧪 실험실: 기본 꺼짐, 맨 위에 경고 */
    private fun labs() {
        val box = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(22), dp(10), dp(22), 0) }
        box.addView(text(getString(R.string.labs_warn), 13f, Color.rgb(255, 180, 60)).apply { setPadding(0, 0, 0, dp(10)) })
        listOf(Triple("lab.volumeKeys", R.string.lab_volume, R.string.lab_volume_desc)).forEach { (key, title, desc) ->
            box.addView(CheckBox(this).apply {
                text = "🧪 " + getString(title); isChecked = Hosts.lab(this@MainActivity, key)
                setOnCheckedChangeListener { _, on -> Hosts.setLab(this@MainActivity, key, on) }
            })
            box.addView(text(getString(desc), 13f, sub).apply { setPadding(dp(32), 0, 0, dp(8)) })
        }
        AlertDialog.Builder(this).setTitle("🧪 " + getString(R.string.labs)).setView(ScrollView(this).apply { addView(box) })
            .setPositiveButton(R.string.close, null).show()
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
                val a = Hosts.normalize(addr.text.toString())
                if (a.isNotEmpty()) { Hosts.upsert(this, Host(a, name.text.toString().trim(), "")); refresh() }
            }
            .setNegativeButton(R.string.cancel, null).show()
    }
}
