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

/** 저장된 PC (주소 · 이름 · 인증서 지문 · 깨우기용 MAC "AA:BB:..,..") */
data class Host(val addr: String, val name: String, val fp: String, val mac: String = "", val p2p: String = "")

object Hosts {
    private fun prefs(c: Context) = c.getSharedPreferences("hosts", Context.MODE_PRIVATE)

    fun load(c: Context): MutableList<Host> {
        val a = JSONArray(prefs(c).getString("list", "[]"))
        return MutableList(a.length()) { i -> a.getJSONObject(i).let { Host(it.getString("addr"), it.optString("name"), it.optString("fp"), it.optString("mac"), it.optString("p2p")) } }
    }

    fun save(c: Context, list: List<Host>) {
        val a = JSONArray()
        list.forEach { a.put(JSONObject().put("addr", it.addr).put("name", it.name).put("fp", it.fp).put("mac", it.mac).put("p2p", it.p2p)) }
        prefs(c).edit().putString("list", a.toString()).apply()
    }

    fun upsert(c: Context, h: Host) {
        val l = load(c)
        val i = l.indexOfFirst { it.addr == h.addr }
        if (i >= 0) l[i] = h.copy(name = h.name.ifBlank { l[i].name }, fp = h.fp.ifBlank { l[i].fp }, mac = h.mac.ifBlank { l[i].mac }, p2p = h.p2p.ifBlank { l[i].p2p }) else l.add(0, h)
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

    /** P2P 연결 코드 (PC 설정 › P2P 직접 연결): 코드나 링크(…#p2p=코드)에서 꺼냄 */
    fun p2pCodeOf(s: String): String? = Regex("""([\w\-]{20,24}\.[\w\-]{40,46})$""").find(s.trim())?.groupValues?.get(1)
    /** PC 가 같은 Wi-Fi 연결 때 알려 준 P2P 코드를 그 주소 · 같은 지문의 PC 들에 저장 (밖에서는 이 코드로 자동 연결) */
    fun setP2p(c: Context, addr: String, fp: String, code: String) {
        if (p2pCodeOf(code) == null) return
        val l = load(c)
        val n = l.map { if (it.addr == addr || (fp.isNotBlank() && it.fp.equals(fp, ignoreCase = true))) it.copy(p2p = code) else it }
        if (n != l) save(c, n)
    }

    /** PC 가 연결 때 알려 준 MAC 을 그 주소 · 같은 지문의 PC 들에 저장 (깨우기용) */
    fun setMac(c: Context, addr: String, fp: String, mac: String) {
        if (mac.isBlank() || mac.length > 200) return
        val l = load(c)
        val n = l.map { if (it.addr == addr || (fp.isNotBlank() && it.fp.equals(fp, ignoreCase = true))) it.copy(mac = mac) else it }
        if (n != l) save(c, n)
    }

    /** 깨우기 (Wake-on-LAN): FF×6 + MAC×16 을 UDP 9 · 7 로 브로드캐스트 (+ PC 주소로도). 보낸 패킷 수 */
    fun wake(macs: String, addr: String): Int {
        var sent = 0
        val targets = mutableSetOf(InetAddress.getByName("255.255.255.255"))
        try { NetworkInterface.getNetworkInterfaces()?.toList()?.forEach { ni -> ni.interfaceAddresses.forEach { ia -> ia.broadcast?.let { targets.add(it) } } } } catch (_: Exception) { }
        try { targets.add(InetAddress.getByName(addr.substringBeforeLast(':').trim('[', ']'))) } catch (_: Exception) { }
        DatagramSocket().use { s ->
            s.broadcast = true
            macs.split(',').map { m -> m.filter { it in "0123456789abcdefABCDEF" } }.filter { it.length == 12 }.forEach { hex ->
                val mac = ByteArray(6) { hex.substring(it * 2, it * 2 + 2).toInt(16).toByte() }
                val pkt = ByteArray(102) { if (it < 6) 0xFF.toByte() else mac[(it - 6) % 6] }
                targets.forEach { t -> listOf(9, 7).forEach { port -> try { s.send(DatagramPacket(pkt, pkt.size, t, port)); sent++ } catch (_: Exception) { } } }
            }
        }
        return sent
    }

    /** 실험실 (기본 꺼짐) */
    fun lab(c: Context, key: String) = c.getSharedPreferences("labs", Context.MODE_PRIVATE).getBoolean(key, false)
    fun setLab(c: Context, key: String, on: Boolean) = c.getSharedPreferences("labs", Context.MODE_PRIVATE).edit().putBoolean(key, on).apply()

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
                    if (j.optString("app") !in listOf("RemoteNow", "FarHand")) continue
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
