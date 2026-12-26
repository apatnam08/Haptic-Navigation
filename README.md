# Adaptive Haptic Navigation Prototype
<p align="center">
  <img src="Media/Prototype.png" width="450">
</p>
A wearable haptic feedback system for investigating how adaptive signaling can help with obstacle avoidance for blind and low-vision (BLV) navigation. The project integrates custom electronics, Arduino firmware, a Unity virtual reality environment, and reinforcement learning.

## Hardware
The wearable prototype uses four eccentric rotating mass (ERM) vibration motors positioned around the torso to communicate directional information. A custom PCB uses MOSFET-based motor drivers and flyback protection, while a CAD motor mount supports the wearable assembly.

## Firmware
The Arduino Uno firmware receives motor control commands from Unity through serial communication at 9600 baud. PWM is used to control the vibration intensity of the four ERM motors.

### Signaling Directions
The four motors provide directional haptic feedback relative to the user's forward direction:

| Motor | Angle | Direction |
|-------|-------|-----------|
| 1 | -90° | Left |
| 2 | -30° | Front-left |
| 3 | +30° | Front-right |
| 4 | +90° | Right |

### Serial Communication
Unity sends the direction and corresponding vibration intensity of each motor to the Arduino.
Example command:
```text
-90:0;-30:100;30:0;90:0;
```

## Unity VR Simulation
A C#-based Unity environment simulates obstacle avoidance under complete blindness and macular degeneration conditions. The simulation handles obstacle generation, state encoding, collision detection, haptic signaling, and performance tracking. Unity sends motor commands to the Arduino through serial communication at 20 Hz.

## Reinforcement Learning
A SARSA reinforcement learning algorithm was implemented in Python to identify vibration patterns that encourage safer navigation.

### Environment Setup
- 2D grid environment with four randomly placed obstacles.
- Agent movement modeled using social forces: a goal force directing the agent toward its destination and a belt force representing the effect of vibration feedback.

### States, Actions, and Rewards
- **States:** Obstacle positions within a forward-facing semicircular sensing region with a radius of 0.8 m.
- **Actions:** Four motors with four intensity levels, producing 256 possible vibration patterns.
- **Rewards:** Positive rewards for progress and goal completion, with penalties for collisions and distance traveled.

### Training and Integration
The agent was trained over 10,000 episodes using SARSA and tested across 500 randomized obstacle configurations. The learned policy is exported as a JSON vector.

### Unity and Hardware Integration
1. Unity identifies nearby obstacles and matches their positions to a corresponding state.
2. The policy vector determines the vibration pattern associated with that state.
3. The vibration pattern is decoded into four individual motor intensities and sent to the Arduino via serial communication.
4. The Arduino firmware adjusts each motor's vibration intensity using PWM.

This process repeats in real time as obstacle positions and user movement change.
