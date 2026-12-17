package com.namu.remotenow

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.NetworkInterface
import java.net.SocketTimeoutException
import java.security.MessageDigest
import java.security.cert.X509Certificate

/** 저장된 PC (주소 · 이름 · 인증서 지문) */
data class Host(val addr: String, val name: String, val fp: String)

object Hosts {
    private fun prefs(c: Context) = c.getSharedPreferences("hosts", Context.MODE_PRIVATE)

    fun load(c: Context): MutableList<Host> {
        val a = JSONArray(prefs(c).getString("list", "[]"))
        return MutableList(a.length()) { i -> a.getJSONObject(i).let { Host(it.getString("addr"), it.optString("name"), it.optString("fp")) } }
    }

    fun save(c: Context, list: List<Host>) {
        val a = JSONArray()
        list.forEach { a.put(JSONObject().put("addr", it.addr).put("name", it.name).put("fp", it.fp)) }
        prefs(c).edit().putString("list", a.toString()).apply()
    }

    fun upsert(c: Context, h: Host) {
        val l = load(c)
        val i = l.indexOfFirst { it.addr == h.addr }
        if (i >= 0) l[i] = h.copy(name = h.name.ifBlank { l[i].name }, fp = h.fp.ifBlank { l[i].fp }) else l.add(0, h)
        save(c, l)
    }

    // ── 토큰: PC 인증서 지문별 (주소가 달라도 같은 PC 면 다시 페어링하지 않음) ──
    private fun tokens(c: Context) = c.getSharedPreferences("tokens", Context.MODE_PRIVATE)
    fun token(c: Context, fp: String): String = if (fp.isBlank()) "" else tokens(c).getString(fp.uppercase(), "") ?: ""
    fun setToken(c: Context, fp: String, t: String) {
        if (fp.isBlank()) return
        tokens(c).edit().apply { if (t.isBlank()) remove(fp.uppercase()) else putString(fp.uppercase(), t) }.apply()
    }
    /** 같은 지문으로 저장된 다른 주소의 PC (같은 PC 를 다른 IP 로) */
    fun sameHost(c: Context, fp: String): Host? = load(c).firstOrNull { it.fp.isNotBlank() && it.fp.equals(fp, ignoreCase = true) }

    /** "192.168.0.10" → "192.168.0.10:48300" */
    fun normalize(input: String): String {
        var s = input.trim().removePrefix("https://").removePrefix("http://").trimEnd('/')
        if (s.isEmpty()) return s
        val isV6 = s.count { it == ':' } > 1 && !s.startsWith("[")
        if (isV6) s = "[$s]"
        if (!s.substringAfterLast(']').contains(':')) s += ":48300"
        return s
    }

    fun fingerprint(c: X509Certificate): String = MessageDigest.getInstance("SHA-256").digest(c.encoded).joinToString("") { "%02X".format(it) }
    fun shortFp(fp: String) = if (fp.length < 24) fp else (0 until 6).joinToString(" ") { fp.substring(it * 4, it * 4 + 4) }

    /** UDP 48301 브로드캐스트로 같은 네트워크의 RemoteNow PC 찾기 (1.5초) */
    fun discover(): List<Host> {
        val found = LinkedHashMap<String, Host>()
        DatagramSocket().use { s ->
            s.broadcast = true
            s.soTimeout = 300
            val msg = "REMOTENOW_DISCOVER".toByteArray()
            val targets = mutableSetOf(InetAddress.getByName("255.255.255.255"))
            try {
                NetworkInterface.getNetworkInterfaces()?.toList()?.forEach { ni -> ni.interfaceAddresses.forEach { ia -> ia.broadcast?.let { targets.add(it) } } }
            } catch (_: Exception) { }
            targets.forEach { t -> try { s.send(DatagramPacket(msg, msg.size, t, 48301)) } catch (_: Exception) { } }
            val end = System.currentTimeMillis() + 1500
            val buf = ByteArray(2048)
            while (System.currentTimeMillis() < end) {
                try {
                    val p = DatagramPacket(buf, buf.size)
                    s.receive(p)
                    val j = JSONObject(String(p.data, 0, p.length))
                    if (j.optString("app") != "RemoteNow") continue
                    val ip = p.address.hostAddress ?: continue
                    val port = j.optInt("port", 48300)
                    val addr = if (port == 48300) "$ip:48300" else "$ip:$port"
                    found[addr] = Host(addr, j.optString("name", ip), j.optString("fp"))
                } catch (_: SocketTimeoutException) { } catch (_: Exception) { }
            }
        }
        return found.values.toList()
    }
}
