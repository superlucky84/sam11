// 휠, 두 손가락 밀기, 벌리기를 macOS에서 바로 받아 확대한 양으로 모은다 (DC-36).
// Unity는 벌리기를 알려 주지 않고, 휠 값도 기기마다 크기가 달라 그대로 쓰기 어렵다.
#import <AppKit/AppKit.h>

static double total;
static id monitor;

static double amount(NSEvent *e) {
    if (e.type == NSEventTypeMagnify) return log(MAX(.5, 1 + e.magnification)) * 1.4;
    // 손을 뗀 뒤 미끄러지는 움직임은 버린다.
    if (e.momentumPhase != NSEventPhaseNone) return 0;
    // 트랙패드는 점 단위로 잘게, 마우스 휠은 칸 단위로 온다.
    return e.hasPreciseScrollingDeltas ? e.scrollingDeltaY * .008 : MAX(-3, MIN(3, e.scrollingDeltaY)) * .16;
}

void Sam11ZoomStart(void) {
    if (monitor) return;
    monitor = [NSEvent addLocalMonitorForEventsMatchingMask:NSEventMaskScrollWheel | NSEventMaskMagnify
        handler:^NSEvent *(NSEvent *e) { total += amount(e); return e; }];
}

/// 마지막으로 부른 뒤 모인 양. 양수면 가까이 간다. 거리는 exp(-값)배가 된다.
double Sam11ZoomTake(void) {
    double t = total;
    total = 0;
    return t;
}
