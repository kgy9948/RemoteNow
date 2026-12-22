// RemoteNow 부팅 애니메이션 장면 (NowKit/Boot/gen_boot.py 가 만든 파일. 고치려면 거기서)
package com.namu.remotenow

internal object BootScene {
    const val LIGHT = 0xFF4AA3FF.toInt()
    const val DARK = 0xFF1D5FD6.toInt()
    const val MS = 980f
    val PARTS = arrayOf(
        "S|M37,35h34a5,5 0 0,1 5,5v21a5,5 0 0,1 -5,5h-34a5,5 0 0,1 -5,-5v-21a5,5 0 0,1 5,-5z|tr 80 480 0 1 io",
        "S|M54,66v8M45,74h18|a 360 460 0 1;y 360 520 -6 0",
        "S|M43,47l8,5l-8,5|x 440 700 -30 0;a 440 540 0 1",
        "F|M60,51a4,4 0 1,0 8,0a4,4 0 1,0 -8,0z|p 64 51;s 680 860 0 1 b",
        "W|690",
    )
}
