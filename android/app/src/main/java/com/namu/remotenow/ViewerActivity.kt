package com.namu.remotenow

import android.annotation.SuppressLint
import android.app.Activity
import android.app.AlertDialog
import android.graphics.Color
import android.net.http.SslError
import android.os.Bundle
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.webkit.JavascriptInterface
import android.webkit.SslErrorHandler
import android.webkit.WebResourceError
import android.webkit.WebResourceRequest
import android.webkit.WebView
import android.webkit.WebViewClient

/**
 * 원격 화면: PC 의 RemoteNow 웹 클라이언트를 WebView 로 연다 (화면 디코딩 · 입력 방식은 웹 클라이언트가 처리).
 * PC 는 자체 서명 인증서라서, 처음 연결할 때 지문을 보여 주고 확인받아 저장 (이후 같은 지문만 자동 허용, 바뀌면 경고).
 */
class ViewerActivity : Activity() {
    private lateinit var web: WebView
    private lateinit var addr: String
    private var asked = false
    @Volatile private var fp = ""   // 이 PC 의 인증서 지문 (토큰 보관 열쇠)
    private var insetJs = ""          // 노치 · 시스템 바 영역 (CSS px) 을 페이지에 알리는 스크립트

    inner class Bridge {
        @JavascriptInterface fun close() = runOnUiThread { finish() }
        @JavascriptInterface fun getToken(): String = Hosts.token(this@ViewerActivity, fp)
        @JavascriptInterface fun setToken(t: String) = Hosts.setToken(this@ViewerActivity, fp, t)
    }

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        addr = intent.getStringExtra("addr") ?: run { finish(); return }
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
            // 메뉴 · 패널이 노치나 시스템 바 밑으로 들어가지 않게: 가려지는 영역을 CSS 변수 (--rn-in-*) 로 알림
            setOnApplyWindowInsetsListener { v, ins ->
                val i = ins.getInsets(WindowInsets.Type.displayCutout() or WindowInsets.Type.systemBars())
                val d = resources.displayMetrics.density
                insetJs = "(function(s){s.setProperty('--rn-in-t','${i.top / d}px');s.setProperty('--rn-in-r','${i.right / d}px');" +
                    "s.setProperty('--rn-in-b','${i.bottom / d}px');s.setProperty('--rn-in-l','${i.left / d}px');" +
                    "dispatchEvent(new Event('rn-insets'))})(document.documentElement.style)"
                pushInsets()
                v.onApplyWindowInsets(ins)
            }
        }
        setContentView(web)
        immersive()
        web.loadUrl("https://$addr/?client=android")
    }

    private fun immersive() {
        window.setDecorFitsSystemWindows(false)
        window.insetsController?.let {
            it.hide(WindowInsets.Type.statusBars() or WindowInsets.Type.navigationBars())
            it.systemBarsBehavior = WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        }
    }

    private fun pushInsets() { if (insetJs.isNotEmpty()) web.evaluateJavascript(insetJs, null) }

    override fun onWindowFocusChanged(hasFocus: Boolean) { super.onWindowFocusChanged(hasFocus); if (hasFocus) immersive() }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        AlertDialog.Builder(this).setMessage(R.string.leave_q)
            .setPositiveButton(R.string.ok) { _, _ -> finish() }.setNegativeButton(R.string.cancel, null).show()
    }

    override fun onDestroy() { try { web.destroy() } catch (_: Exception) { }; super.onDestroy() }

    inner class Client : WebViewClient() {
        override fun onPageFinished(view: WebView, url: String) { pushInsets() }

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
                .setPositiveButton(R.string.retry) { _, _ -> view.loadUrl("https://$addr/?client=android") }
                .setNegativeButton(R.string.close) { _, _ -> finish() }.show()
        }
    }
}
