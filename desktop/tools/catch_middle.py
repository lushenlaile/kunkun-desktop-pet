"""Choreography between the ball release and the front-facing arm circles."""


def add_middle(key):
    key('B1', 150, '离球后双臂成U形，侧转', x=2, tilt=-2)
    key('B2', 175, '后勾脚转背', x=5, y=-3, tilt=2)
    key('B2', 175, x=7, y=-1, tilt=0.9)

    # The planted stance keeps the same ground offset through both shoulder sets.
    key('B3', 270, '双脚外八，左肩预抬', x=7, sy=0.983, tilt=-0.45)
    key('B3', 160, x=7, sy=0.991, tilt=-0.8)
    key('B4', 120, '第一组，右上顶肩', x=7, sy=1.023, tilt=0.8)
    key('B4', 150, x=7, sy=1.007, tilt=0.38)
    key('B5', 255, '右肩收回', x=7, sy=0.998)
    key('B5', 100, x=7, sx=1.007, sy=0.975, tilt=-0.4)
    key('B6', 125, '第一组，右下发力', x=7, sx=1.018, sy=0.95, tilt=0.8)
    key('B6', 125, x=7, sx=1.006, sy=0.966, tilt=0.38)

    key('B5', 255, '两组之间收肩起身', x=7, sy=0.986)
    key('B3', 205, '第二组，左肩预抬', x=7, sy=0.998, tilt=-0.65)
    key('B7', 120, '第二组，右上顶肩', x=7, sy=1.027, tilt=0.9)
    key('B7', 145, x=7, sy=1.008, tilt=0.46)
    key('B5', 255, '再收右肩', x=7, sy=0.993)
    key('B5', 100, x=7, sx=1.012, sy=0.972, tilt=-0.44)
    key('B8', 125, '第二组，右下发力', x=7, sx=1.018, sy=0.943, tilt=0.84)
    key('B8', 185, x=7, sx=1.009, sy=0.963, tilt=0.62)

    key('C1', 220, '左脚内勾，右脚承重回转', x=7, sy=0.987, tilt=2)
    key('B1', 115, '经过侧面回头', x=4, tilt=-0.4)
    key('C2', 280, '回到正面，甩开双臂', x=2, sy=1.012, tilt=-2.4)
    key('C2', 235, x=3, sy=0.996, tilt=-0.85)
    key('C2', 200, '屈膝准备勾跳', x=4, sx=1.01, sy=0.967, tilt=0.5)

    key('C3', 105, '并脚向右勾跳', x=8, y=-8, tilt=1.2)
    key('C3', 155, x=10, y=-13, sy=1.003, tilt=1.8)
    key('C4', 185, '左脚先落，向下交臂', x=10, sy=0.957, tilt=1.1)
    key('C4', 140, x=10, sy=0.976, tilt=0.35)
    key('C5', 290, '右脚跟上，双手往后', x=10, sy=0.988, tilt=-0.75)
    key('C6', 310, '左脚小步向前', x=8, sy=1.006, tilt=0.85)
    key('C6', 155, x=7, sy=0.987, tilt=0.5)
    key('C5', 280, '右脚接第二小步', x=5, sy=0.991, tilt=-0.85)
    key('C5', 190, x=3, sy=1.002, tilt=-0.45)

    key('C7', 250, '手臂向舞者左侧扫开', x=2, sy=1.011, tilt=1.4)
    key('C7', 285, x=0, sy=0.991, tilt=0.95)
    key('C7', 365, x=-1, sy=0.982, tilt=0.55)
