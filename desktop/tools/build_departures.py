from build_entrances import actor, ball, packed_pose, resting_layers, write_action


def salute_flight(poses):
    def bird(pose, x=150, feet=237, scale=0.50, curve="smooth"):
        return actor(poses, pose, x, feet, scale, curve)

    def airborne(x, feet):
        scale = 0.217
        return packed_pose([117, 135, 1020, 1020], "arms-up.png",
                           x - 510 * scale, feet - 971.5 * scale, scale)

    # Negative stage coordinates continue up to the top edge of the current monitor.
    keys = [
        (0, resting_layers(0)),
        (135, [bird(1), ball(104, 181, 4, "smooth", 49)]),
        (365, [bird(2), ball(104, 182, 9, "smooth", 49)]),
        (865, [bird(2), ball(104, 182, 9, "smooth", 49)]),
        (1050, [bird(3, 148), ball(96, 146, 21, "rise", 49)]),
        (1225, [bird(4, 150), ball(93, 66, 45, "linear", 48)]),
        (1390, [bird(4, 151), ball(98, 9, 124, "linear", 47)]),
        (1510, [bird(5, 151), ball(103, -25, 190, "linear", 46)]),
        (1770, [bird(5, 151), ball(112, -297, 317, "linear", 45)]),
        (2095, [bird(5, 151), ball(122, -703, 540, "linear", 44)]),
        (2175, [bird(5, 151)]),
        (2320, [bird(6, 151)]),
        (2530, [bird(6, 151, 237, 0.50, "fall")]),
        (2655, [bird(7, 151, 213, 0.50, "fall")]),
        (2830, [airborne(149, 89)]),
        (2970, [airborne(147, -32)]),
        (3190, [airborne(143, -242)]),
        (3500, [airborne(135, -697)]),
        (3590, []),
    ]
    return keys, 3790


def psychic_ball(poses):
    def bird(pose, x=150, scale=0.50):
        return actor(poses, pose, x, 237, scale, "smooth")

    def orb(x, y, angle, curve, size):
        layer = ball(x, y, angle + 180, curve, size)
        layer.update(image="basketball-closeup.png", source=[58, 69, 1111, 1111])
        return layer

    keys = [
        (0, [resting_layers(0)[0], orb(106, 182, 0, "smooth", 49)]),
        (185, [bird(1), orb(106, 189, 0, "smooth", 49)]),
        (385, [bird(2), orb(104, 199, -8, "smooth", 49)]),
        (730, [bird(2), orb(104, 199, -8, "smooth", 49)]),
        (990, [bird(3), orb(156, 188, 11, "smooth", 48)]),
        (1170, [bird(4, 152), orb(199, 164, 31, "rise", 46)]),
        (1435, [bird(4, 150), orb(242, 140, 95, "smooth", 45)]),
        (1710, [bird(5, 148), orb(267, 142, 155, "smooth", 45)]),
        (1860, [bird(5, 146), orb(268, 146, 172, "smooth", 45)]),
        (2090, [bird(6, 145), orb(251, 149, 106, "smooth", 45)]),
        (2370, [bird(6, 144), orb(201, 157, -17, "smooth", 46)]),
        (2675, [bird(7, 144), orb(174, 160, -94, "smooth", 47)]),
        (2980, [bird(8, 145), orb(173, 160, -128, "smooth", 48)]),
        (3265, [bird(8, 145), orb(161, 148, -154, "smooth", 155)]),
        (3550, [bird(8, 145), orb(148, 137, -182, "smooth", 301)]),
        (3630, [orb(148, 137, -186, "smooth", 301)]),
        (3740, [orb(148, 137, -189, "fall", 301)]),
        (3975, [orb(148, 137, -218, "rise", 123)]),
        (4240, [orb(148, 137, -309, "smooth", 0.75)]),
        (4280, []),
    ]
    return keys, 4500


if __name__ == "__main__":
    write_action("salute-flight-exit", "敬礼飞天离场", [223] * 8, salute_flight, 75)
    write_action("psychic-ball-exit", "念力篮球离场", [224] * 8, psychic_ball, 80)
