package com.namu.remotenow

import android.annotation.SuppressLint
import android.app.Activity
import android.app.AlertDialog
import android.content.ClipData
import android.content.ClipboardManager
import android.content.ContentValues
import android.content.Intent
import android.graphics.Color
import android.net.Uri
import android.net.http.SslError
import android.os.Bundle
import android.os.Environment
import android.provider.MediaStore
import android.util.Base64
import android.view.KeyEvent
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.webkit.JavascriptInterface
import android.webkit.SslErrorHandler
import android.webkit.ValueCallback
import android.webkit.WebChromeClient
import android.webkit.WebResourceError
import android.webkit.WebResourceRequest
import android.webkit.WebView
import android.webkit.WebViewClient
import android.widget.Toast
import java.net.URL
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import javax.net.ssl.HttpsURLConnection
import javax.net.ssl.SSLContext
import javax.net.ssl.TrustManager
import javax.net.ssl.X509TrustManager
import kotlin.concurrent.thread

/**
 * 원격 화면: PC 의 RemoteNow 웹 클라이언트를 WebView 로 연다 (화면 디코딩 · 입력 방식은 웹 클라이언트가 처리).
 * PC 는 자체 서명 인증서라서, 처음 연결할 때 지문을 보여 주고 확인받아 저장 (이후 같은 지문만 자동 허용, 바뀌면 경고).
 */
class ViewerActivity : Activity() {
    private lateinit var web: WebView
    private lateinit var addr: String
    private var asked = false
    @Volatile private var fp = ""   // 이 PC 의 인증서 지문 (토큰 보관 열쇠)
    @Volatile private var p2p: String? = null
    private var started: android.net.Network? = null   // 이 화면을 열 때의 네트워크
    private fun network() = getSystemService(android.net.ConnectivityManager::class.java)?.activeNetwork
    private var insetJs = ""          // 노치 · 시스템 바 영역 (CSS px) 을 페이지에 알리는 스크립트

    inner class Bridge {
        @JavascriptInterface fun close() = runOnUiThread { finish() }
        /** 연결이 끊긴 뒤 이 주소로 계속 닿지 않음 (집 밖으로 나감): 저장해 둔 P2P 코드가 있으면 그것으로 다시 엶 */
        @JavascriptInterface fun reopen() { val code = Hosts.load(this@ViewerActivity).firstOrNull { it.addr == addr }?.p2p.orEmpty(); if (code.isBlank() || p2p != null) return
            // 폰의 네트워크가 그대로면 PC 가 다시 켜지는 중일 수 있으므로 이 주소로 계속 기다림
            val now = network(); if (now == null || now == started) return
            thread {
                val host = addr.substringBeforeLast(':').trim('[', ']'); val port = addr.substringAfterLast(':').toIntOrNull() ?: 48300
                val up = try { java.net.Socket().use { it.connect(java.net.InetSocketAddress(host, port), 2500); true } } catch (_: Exception) { false }
                if (!up) runOnUiThread { if (!isDestroyed && p2p == null) { p2p = code; Toast.makeText(this@ViewerActivity, R.string.p2p_via, Toast.LENGTH_SHORT).show(); web.loadUrl(startUrl()) } }
            }
        }
        @JavascriptInterface fun getToken(): String = Hosts.token(this@ViewerActivity, fp)
        @JavascriptInterface fun setToken(t: String) = Hosts.setToken(this@ViewerActivity, fp, t)
        /** 깨우기(Wake-on-LAN)용 MAC 을 PC 목록에 저장 */
        @JavascriptInterface fun setMacs(m: String) = Hosts.setMac(this@ViewerActivity, addr, fp, m)
        /** P2P 연결 코드 (같은 Wi-Fi 로 연결했을 때 PC 가 알려 줌) */
        @JavascriptInterface fun setP2p(code: String) = Hosts.setP2p(this@ViewerActivity, addr, fp, code)
        /** 스크린샷 (PNG, base64) → 사진/RemoteNow */
        @JavascriptInterface fun saveImage(name: String, b64: String): Boolean = try {
            val bytes = Base64.decode(b64, Base64.DEFAULT)
            val v = ContentValues().apply {
                put(MediaStore.Images.Media.DISPLAY_NAME, safe(name)); put(MediaStore.Images.Media.MIME_TYPE, "image/png")
                put(MediaStore.Images.Media.RELATIVE_PATH, Environment.DIRECTORY_PICTURES + "/RemoteNow")
            }
            val uri = contentResolver.insert(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, v)!!
            contentResolver.openOutputStream(uri)!!.use { it.write(bytes) }
            true
        } catch (_: Exception) { false }
        /** PC 에서 파일 받기: PC 인증서 지문을 확인하며 받아 다운로드/RemoteNow 에 저장 */
        @JavascriptInterface fun download(path: String, name: String) { if (path.startsWith("/api/download/")) thread { fetch(path, safe(name)) } }
        /** 이 앱이 할 수 있는 것 (페이지는 여기 있는 것만 씀: 옛 앱에는 이 함수가 없음) */
        @JavascriptInterface fun features(): String = "files,notify"
        /** 지켜보기: 알림 허용은 처음 쓸 때 한 번만 물음 */
        @JavascriptInterface fun askNotify() = runOnUiThread { WatchNote.ask(this@ViewerActivity) }
        /** 지켜보기 결과 알림 (제목은 앱이 정하고, 3초에 한 번까지) */
        @JavascriptInterface fun notify(title: String, text: String) = WatchNote.show(this@ViewerActivity, text)
        /** 실험실: PC 클립보드 자동으로 받기 */
        @JavascriptInterface fun setClip(t: String) = runOnUiThread {
            try { (getSystemService(CLIPBOARD_SERVICE) as ClipboardManager).setPrimaryClip(ClipData.newPlainText("FarHand", t)) } catch (_: Exception) { }
        }
    }

    private fun safe(n: String) = n.filter { it !in "\\/:*?\"<>|" && it >= ' ' }.trim().take(120).ifEmpty { "file" }
    private fun toast(s: String) = runOnUiThread { Toast.makeText(this, s, Toast.LENGTH_LONG).show() }

    private fun fetch(path: String, name: String) {
        val pin = fp
        if (pin.isBlank()) { toast(getString(R.string.dl_fail, name)); return }
        try {
            // 자체 서명 인증서: 이 PC 의 지문과 같을 때만 받는다
            val tm = object : X509TrustManager {
                override fun checkClientTrusted(chain: Array<out X509Certificate>?, authType: String?) { throw CertificateException() }
                override fun checkServerTrusted(chain: Array<out X509Certificate>?, authType: String?) {
                    if (chain.isNullOrEmpty() || !Hosts.fingerprint(chain[0]).equals(pin, ignoreCase = true)) throw CertificateException("fingerprint")
                }
                override fun getAcceptedIssuers(): Array<X509Certificate> = arrayOf()
            }
            val ssl = SSLContext.getInstance("TLS").apply { init(null, arrayOf<TrustManager>(tm), null) }
            val c = URL("https://$addr$path").openConnection() as HttpsURLConnection
            c.sslSocketFactory = ssl.socketFactory
            c.hostnameVerifier = javax.net.ssl.HostnameVerifier { _, _ -> true }   // 주소 대신 지문으로 확인
            c.connectTimeout = 8000; c.readTimeout = 30000
            if (c.responseCode != 200) throw Exception("HTTP ${c.responseCode}")
            val v = ContentValues().apply {
                put(MediaStore.Downloads.DISPLAY_NAME, name)
                put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/RemoteNow")
                put(MediaStore.Downloads.IS_PENDING, 1)
            }
            val uri = contentResolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, v) ?: throw Exception("insert")
            try {
                contentResolver.openOutputStream(uri)!!.use { out -> c.inputStream.use { it.copyTo(out, 1 shl 16) } }
                contentResolver.update(uri, ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }, null, null)
            } catch (e: Exception) { contentResolver.delete(uri, null, null); throw e }
            toast(getString(R.string.dl_done, name))
        } catch (_: Exception) { toast(getString(R.string.dl_fail, name)) }
    }

    /** 같은 Wi-Fi: PC 주소 그대로. P2P: 웹사이트의 같은 화면이 WebRTC 로 PC 에 붙음 */
    private fun startUrl(): String = p2p?.let { "https://kgy9948.github.io/FarHand/app/?client=android#p2p=$it" } ?: "https://$addr/?client=android"

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        addr = intent.getStringExtra("addr") ?: run { finish(); return }
        p2p = intent.getStringExtra("p2p"); started = network()
        fp = Hosts.load(this).firstOrNull { it.addr == addr }?.fp ?: ""
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        web = WebView(this).apply {
            setBackgroundColor(Color.BLACK)
            settings.javaScriptEnabled = true
            settings.domStorageEnabled = true
            settings.mediaPlaybackRequiresUserGesture = false
            settings.setSupportZoom(false)
            settings.builtInZoomControls = false
            settings.loadWithOverviewMode = false
            addJavascriptInterface(Bridge(), "RNAndroid")
            webViewClient = Client()
            webChromeClient = Chrome()   // 페이지의 확인 창(confirm) · 파일 고르기가 앱에서도 뜨게
            // 메뉴 · 패널이 노치나 시스템 바 밑으로 들어가지 않게: 가려지는 영역을 CSS 변수 (--rn-in-*) 로 알림
            setOnApplyWindowInsetsListener { v, ins ->
                val i = ins.getInsets(WindowInsets.Type.displayCutout() or WindowInsets.Type.systemBars())
                val d = resources.displayMetrics.density
                insetJs = "(function(s){s.setProperty('--rn-in-t','${i.top / d}px');s.setProperty('--rn-in-r','${i.right / d}px');" +
                    "s.setProperty('--rn-in-b','${i.bottom / d}px');s.setProperty('--rn-in-l','${i.left / d}px');" +
                    // 폰 키보드 높이: 아래에 있는 패널이 그 위로 올라감 (예전에는 쓰고 있는 칸이 키보드에 가렸음)
                    "s.setProperty('--rn-kb','${ins.getInsets(WindowInsets.Type.ime()).bottom / d}px');" +
                    "dispatchEvent(new Event('rn-insets'))})(document.documentElement.style)"
                pushInsets()
                v.onApplyWindowInsets(ins)
            }
        }
        setContentView(web)
        Labs.maxRefresh(this)
        immersive()
        web.loadUrl(startUrl())
    }

    // 파일 보내기 · 사진 보내기: 시스템의 파일 고르기 화면 (권한 없이, 고른 것만 읽음)
    private var picking: ValueCallback<Array<Uri>>? = null
    inner class Chrome : WebChromeClient() {
        override fun onShowFileChooser(view: WebView, cb: ValueCallback<Array<Uri>>, params: FileChooserParams): Boolean {
            picking?.onReceiveValue(null); picking = cb
            val i = Intent(Intent.ACTION_GET_CONTENT).addCategory(Intent.CATEGORY_OPENABLE)
                .setType(params.acceptTypes.firstOrNull { it.contains('/') } ?: "*/*")
                .putExtra(Intent.EXTRA_ALLOW_MULTIPLE, params.mode == FileChooserParams.MODE_OPEN_MULTIPLE)
            return try { @Suppress("DEPRECATION") startActivityForResult(i, PICK); true } catch (_: Exception) { picking = null; false }
        }
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(code: Int, result: Int, data: Intent?) {
        @Suppress("DEPRECATION") super.onActivityResult(code, result, data)
        if (code != PICK) return
        val many = data?.clipData?.let { c -> List(c.itemCount) { c.getItemAt(it).uri } }
        // content: 만 (다른 앱이 file: 주소로 이 앱의 내부 파일을 가리키지 못하게)
        val uris = (many ?: listOfNotNull(data?.data)).filter { it.scheme == "content" && it.authority != "$packageName.fileprovider" }
        picking?.onReceiveValue(if (result == RESULT_OK && uris.isNotEmpty()) uris.toTypedArray() else null); picking = null
    }
    private companion object { const val PICK = 41 }

    private fun immersive() {
        window.setDecorFitsSystemWindows(false)
        window.insetsController?.let {
            it.hide(WindowInsets.Type.statusBars() or WindowInsets.Type.navigationBars())
            it.systemBarsBehavior = WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        }
    }

    private fun pushInsets() { if (insetJs.isNotEmpty()) web.evaluateJavascript(insetJs, null) }

    /** 🧪 실험실 '볼륨 키로 클릭': 볼륨 올림 = 왼쪽 버튼, 내림 = 오른쪽 버튼 (누르고 있으면 끌기) */
    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        val k = event.keyCode
        if ((k == KeyEvent.KEYCODE_VOLUME_UP || k == KeyEvent.KEYCODE_VOLUME_DOWN) && Hosts.lab(this, "lab.volumeKeys")) {
            if (event.repeatCount == 0 && (event.action == KeyEvent.ACTION_DOWN || event.action == KeyEvent.ACTION_UP)) {
                val b = if (k == KeyEvent.KEYCODE_VOLUME_UP) "left" else "right"
                web.evaluateJavascript("window.rnLab&&rnLab.volKey('$b',${event.action == KeyEvent.ACTION_DOWN})", null)
            }
            return true
        }
        return super.dispatchKeyEvent(event)
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) { super.onWindowFocusChanged(hasFocus); if (hasFocus) immersive() }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        // 열려 있는 패널 · 묻는 창 · 메뉴가 있으면 그것부터 닫음
        web.evaluateJavascript("!!(window.rnBack&&rnBack())") { r ->
            if (r == "true" || isFinishing || isDestroyed) return@evaluateJavascript
            AlertDialog.Builder(this).setMessage(R.string.leave_q)
                .setPositiveButton(R.string.ok) { _, _ -> finish() }.setNegativeButton(R.string.cancel, null).show()
        }
    }

    // 🧪 실험실: 원격 화면이 보이는 동안만 (화면을 떠나면 바로 원래대로)
    private var wifiLock: android.net.wifi.WifiManager.WifiLock? = null
    override fun onResume() { super.onResume(); WatchNote.seen(this) }
    override fun onStart() { super.onStart(); Labs.animOff(this); wifiLock = Labs.wifiLock(this) }
    override fun onStop() { try { wifiLock?.release() } catch (_: Exception) { }; wifiLock = null; Labs.restore(this); super.onStop() }

    override fun onDestroy() { try { web.destroy() } catch (_: Exception) { }; super.onDestroy() }

    inner class Client : WebViewClient() {
        override fun onPageFinished(view: WebView, url: String) { pushInsets() }
        /** 메모리가 모자라 화면 엔진이 꺼짐: 앱까지 꺼지지 않게 이 화면만 다시 엶 */
        override fun onRenderProcessGone(view: WebView, detail: android.webkit.RenderProcessGoneDetail): Boolean { if (!isFinishing) recreate(); return true }

        override fun shouldOverrideUrlLoading(view: WebView, request: WebResourceRequest): Boolean = request.url.host != addr.substringBefore(':').trim('[', ']')

        override fun onReceivedSslError(view: WebView, handler: SslErrorHandler, error: SslError) {
            val x509 = error.certificate.x509Certificate
            if (x509 == null) { handler.cancel(); return }
            val fp = Hosts.fingerprint(x509)
            val saved = Hosts.load(this@ViewerActivity).firstOrNull { it.addr == addr }
            if (saved != null && saved.fp.equals(fp, ignoreCase = true)) { this@ViewerActivity.fp = fp; handler.proceed(); return }
            // 이 주소는 처음이지만 같은 지문의 PC 를 이미 믿었으면 (내부망 IP ↔ VPN IP) 그대로 믿음
            if (saved == null || saved.fp.isBlank()) Hosts.sameHost(this@ViewerActivity, fp)?.let { same ->
                Hosts.upsert(this@ViewerActivity, Host(addr, saved?.name?.ifBlank { null } ?: same.name, fp))
                this@ViewerActivity.fp = fp; handler.proceed(); return
            }
            if (asked) { handler.cancel(); return }
            asked = true
            val msg = if (saved != null && saved.fp.isNotEmpty()) getString(R.string.cert_changed, addr, Hosts.shortFp(saved.fp), Hosts.shortFp(fp))
                      else getString(R.string.cert_first, addr, Hosts.shortFp(fp))
            AlertDialog.Builder(this@ViewerActivity).setMessage(msg).setCancelable(false)
                .setPositiveButton(R.string.trust) { _, _ ->
                    Hosts.upsert(this@ViewerActivity, Host(addr, saved?.name ?: "", fp)); this@ViewerActivity.fp = fp; asked = false; handler.proceed()
                }
                .setNegativeButton(R.string.cancel) { _, _ -> handler.cancel(); finish() }.show()
        }

        override fun onReceivedError(view: WebView, request: WebResourceRequest, error: WebResourceError) {
            if (!request.isForMainFrame) return
            AlertDialog.Builder(this@ViewerActivity).setMessage(getString(R.string.load_error, addr)).setCancelable(false)
                .setPositiveButton(R.string.retry) { _, _ -> view.loadUrl(startUrl()) }
                .setNegativeButton(R.string.close) { _, _ -> finish() }.show()
        }
    }
}
