// FPV Koblenz: screen recorder plugin for macOS (H.264 in an MP4 through AVAssetWriter, which uses VideoToolbox's
// hardware encoder on Apple silicon) and a small "REC" badge in a window of its own, which the recording does not contain.
// Built with tools/build_recorder.sh into FPVRecorder.bundle (the file Unity loads). C interface, called from ScreenRecorder.cs.
//   FPVRec_Start(path, outW, outH, srcW, srcH, fps, kbps)  1 = running; frames of srcW x srcH are fitted into outW x outH (bars, no stretching)
//   FPVRec_Push(bgra, w, h, pts)         1 = written, 0 = encoder busy (frame dropped), -1 = error
//   FPVRec_Stop(endPts)                  finishes the file in the background; poll FPVRec_Status
//   FPVRec_Status                        0 idle, 1 recording, 2 finishing, 3 finished, 4 failed
//   FPVRec_Overlay(text, visible)        the REC badge
#import <Foundation/Foundation.h>
#import <AVFoundation/AVFoundation.h>
#import <AppKit/AppKit.h>
#import <CoreVideo/CoreVideo.h>
#include <string.h>

#define EXPORT __attribute__((visibility("default")))

static AVAssetWriter *gWriter;
static AVAssetWriterInput *gInput;
static AVAssetWriterInputPixelBufferAdaptor *gAdaptor;
static volatile int gStatus;
static NSString *gError = @"";
static volatile long gFrames, gDropped;
static int gW, gH, gFps;
static const int kTimescale = 90000;

static void SetError(NSString *s) { gError = s ?: @""; }

EXPORT int FPVRec_Start(const char *path, int outW, int outH, int w, int h, int fps, int kbps)
{
    @autoreleasepool {
        if (gStatus == 1 || gStatus == 2) { SetError(@"Aufnahme läuft schon"); return 0; }
        gFrames = 0; gDropped = 0; gW = w; gH = h; gFps = fps; SetError(@"");
        NSString *p = [NSString stringWithUTF8String:path];
        NSURL *url = [NSURL fileURLWithPath:p];
        [[NSFileManager defaultManager] createDirectoryAtPath:[p stringByDeletingLastPathComponent] withIntermediateDirectories:YES attributes:nil error:nil];
        [[NSFileManager defaultManager] removeItemAtURL:url error:nil];
        NSError *err = nil;
        gWriter = [[AVAssetWriter alloc] initWithURL:url fileType:AVFileTypeMPEG4 error:&err];
        if (!gWriter) { SetError(err.localizedDescription); gStatus = 4; return 0; }
        NSDictionary *props = @{
            AVVideoAverageBitRateKey: @(kbps * 1000),
            AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel,
            AVVideoMaxKeyFrameIntervalKey: @(fps * 2),
            AVVideoExpectedSourceFrameRateKey: @(fps),
            AVVideoAllowFrameReorderingKey: @NO,
        };
        NSDictionary *settings = @{ AVVideoCodecKey: AVVideoCodecTypeH264, AVVideoWidthKey: @(outW), AVVideoHeightKey: @(outH), AVVideoScalingModeKey: AVVideoScalingModeResizeAspect, AVVideoCompressionPropertiesKey: props };
        gInput = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:settings];
        gInput.expectsMediaDataInRealTime = YES;
        NSDictionary *src = @{ (id)kCVPixelBufferPixelFormatTypeKey: @(kCVPixelFormatType_32BGRA), (id)kCVPixelBufferWidthKey: @(w), (id)kCVPixelBufferHeightKey: @(h) };
        gAdaptor = [AVAssetWriterInputPixelBufferAdaptor assetWriterInputPixelBufferAdaptorWithAssetWriterInput:gInput sourcePixelBufferAttributes:src];
        if (![gWriter canAddInput:gInput]) { SetError(@"Encoder nimmt das Format nicht an"); gStatus = 4; return 0; }
        [gWriter addInput:gInput];
        if (![gWriter startWriting]) { SetError(gWriter.error.localizedDescription); gStatus = 4; return 0; }
        [gWriter startSessionAtSourceTime:kCMTimeZero];
        gStatus = 1;
        return 1;
    }
}

EXPORT int FPVRec_Push(const unsigned char *data, int w, int h, double pts)
{
    @autoreleasepool {
        if (gStatus != 1 || data == NULL) return -1;
        if (w != gW || h != gH) { SetError(@"Bildgröße stimmt nicht"); return -1; }
        if (gWriter.status == AVAssetWriterStatusFailed) { SetError(gWriter.error.localizedDescription); gStatus = 4; return -1; }
        if (!gInput.readyForMoreMediaData) { gDropped++; return 0; }
        CVPixelBufferRef pb = NULL;
        CVReturn r = gAdaptor.pixelBufferPool ? CVPixelBufferPoolCreatePixelBuffer(NULL, gAdaptor.pixelBufferPool, &pb) : kCVReturnError;
        if (r != kCVReturnSuccess || !pb) { gDropped++; return 0; }
        CVPixelBufferLockBaseAddress(pb, 0);
        unsigned char *dst = (unsigned char *)CVPixelBufferGetBaseAddress(pb);
        size_t bpr = CVPixelBufferGetBytesPerRow(pb), row = (size_t)w * 4;
        if (bpr == row) memcpy(dst, data, row * (size_t)h);
        else for (int y = 0; y < h; y++) memcpy(dst + y * bpr, data + (size_t)y * row, row);
        CVPixelBufferUnlockBaseAddress(pb, 0);
        BOOL ok = [gAdaptor appendPixelBuffer:pb withPresentationTime:CMTimeMakeWithSeconds(pts, kTimescale)];
        CVPixelBufferRelease(pb);
        if (!ok) { SetError(gWriter.error.localizedDescription ?: @"Schreiben fehlgeschlagen"); gStatus = 4; return -1; }
        gFrames++;
        return 1;
    }
}

EXPORT int FPVRec_Stop(double endPts)
{
    @autoreleasepool {
        if (gStatus != 1) return 0;
        gStatus = 2;
        AVAssetWriter *w = gWriter;
        [gInput markAsFinished];
        [w endSessionAtSourceTime:CMTimeMakeWithSeconds(endPts, kTimescale)];
        [w finishWritingWithCompletionHandler:^{
            if (w.status == AVAssetWriterStatusCompleted) gStatus = 3;
            else { SetError(w.error.localizedDescription ?: @"Datei nicht fertig"); gStatus = 4; }
        }];
        return 1;
    }
}

EXPORT int FPVRec_Status(void) { return gStatus; }
EXPORT long FPVRec_Frames(void) { return gFrames; }
EXPORT long FPVRec_Dropped(void) { return gDropped; }
EXPORT const char *FPVRec_Error(void) { return gError.UTF8String; }
EXPORT void FPVRec_Reset(void) { if (gStatus != 1 && gStatus != 2) gStatus = 0; }

// ---- the REC badge: a small borderless window above the game window; it is not part of the game's picture ----

static NSPanel *gPanel;
static NSTextField *gLabel;
static int gOverlayErrorLogged;

static NSWindow *GameWindow(void)
{
    NSWindow *w = NSApp.mainWindow ?: NSApp.keyWindow;
    if (w && ![w isKindOfClass:[NSPanel class]]) return w;
    for (NSWindow *c in NSApp.windows) if (c.isVisible && ![c isKindOfClass:[NSPanel class]] && c.frame.size.width > 200) return c;
    return nil;
}

EXPORT void FPVRec_Overlay(const char *text, int visible)
{
    NSString *t = text ? [NSString stringWithUTF8String:text] : @"";
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            if (!visible) { [gPanel orderOut:nil]; return; }
            NSWindow *game = GameWindow();
            if (!game) { if (!gOverlayErrorLogged++) NSLog(@"FPVRecorder: kein Spielfenster für die REC-Anzeige"); return; }
            if (!gPanel) {
                gPanel = [[NSPanel alloc] initWithContentRect:NSMakeRect(0, 0, 150, 30)
                                                    styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
                                                      backing:NSBackingStoreBuffered defer:NO];
                gPanel.level = NSStatusWindowLevel;
                gPanel.opaque = NO;
                gPanel.hasShadow = NO;
                gPanel.backgroundColor = [NSColor colorWithWhite:0 alpha:0.55];
                gPanel.ignoresMouseEvents = YES;
                gPanel.hidesOnDeactivate = NO;
                gPanel.releasedWhenClosed = NO;
                gPanel.collectionBehavior = NSWindowCollectionBehaviorCanJoinAllSpaces | NSWindowCollectionBehaviorFullScreenAuxiliary | NSWindowCollectionBehaviorStationary;
                gPanel.contentView.wantsLayer = YES;
                gPanel.contentView.layer.cornerRadius = 8;
                gLabel = [NSTextField labelWithString:@""];
                gLabel.frame = NSMakeRect(0, 5, 150, 20);
                gLabel.alignment = NSTextAlignmentCenter;
                gLabel.font = [NSFont monospacedDigitSystemFontOfSize:15 weight:NSFontWeightBold];
                gLabel.textColor = [NSColor whiteColor];
                [gPanel.contentView addSubview:gLabel];
            }
            NSMutableAttributedString *a = [[NSMutableAttributedString alloc] initWithString:@"● " attributes:@{ NSForegroundColorAttributeName: [NSColor colorWithRed:1 green:0.2 blue:0.2 alpha:1], NSFontAttributeName: gLabel.font }];
            [a appendAttributedString:[[NSAttributedString alloc] initWithString:t attributes:@{ NSForegroundColorAttributeName: [NSColor whiteColor], NSFontAttributeName: gLabel.font }]];
            gLabel.attributedStringValue = a;
            NSRect f = game.frame;
            [gPanel setFrame:NSMakeRect(NSMidX(f) - 75, NSMaxY(f) - 30 - 14, 150, 30) display:YES];
            if (!gPanel.isVisible) [gPanel orderFrontRegardless];
        }
    });
}

EXPORT int FPVRec_OverlayVisible(void) { return gPanel && gPanel.isVisible ? 1 : 0; }
