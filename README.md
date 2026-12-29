# Wearable Haptic Navigation Prototype \n & Reinforcement Learning
A wearable haptic feedback prototype and reinforcement learning approach for studying how adaptive signaling can help with obstacle avoidance for blind and low-vision (BLV) navigation. The system integrates custom electronics, Arduino firmware, a Unity VR simulation, and a SARSA-based signaling algorithm.

## Hardware
<p align="center">
  <img src=".github/images/Prototype.png" width="450">
  <img src=".github/images/Assembled_PCB.png" width="240">
</p>
The wearable prototype uses four eccentric rotating mass (ERM) vibration motors positioned around the torso to communicate directional information. A custom PCB uses MOSFET-based motor drivers and flyback protection, while CAD motor mounts house each assembly. The system connects to a wearable waist trainer belt and is powered by a battery.

## Firmware
The Arduino Mega 2560 firmware receives motor control commands from Unity through serial communication at 9600 baud. PWM is used to control the vibration intensity of the four ERM motors.

### Signaling Directions

The four motors provide directional haptic feedback relative to the user's forward direction:
<p align="center">
  <img src=".github/images/Signaling_Model.png" width="350">
</p>

### Serial Communication
Unity sends the direction and corresponding vibration intensity of each motor to the Arduino.
Example command:
```text
-90:100;-30:0;30:0;90:0;
```

## Unity VR Simulation
<table align="center">
  <tr>
    <th>Instructions</th>
    <th>Tutorial</th>
  </tr>
  <tr>
    <td><img src=".github/images/VR_Instructions.png" width="350" height="210"></td>
    <td><img src=".github/images/VR_Tutorial.png" width="350" height="210"></td>
  </tr>
  <tr>
    <th>Obstacle Course</th>
    <th>Macular Degeneration</th>
  </tr>
  <tr>
    <td><img src=".github/images/VR_Environment.png" width="350" height="210"></td>
    <td><img src=".github/images/Macular_Degeneration.png" width="350" height="210"></td>
  </tr>
</table>

A C#-based Unity environment simulates obstacle avoidance under complete blindness and macular degeneration conditions. The simulation handles obstacle generation, state encoding, collision detection, haptic signaling, and performance tracking. Unity sends motor commands to the Arduino through serial communication at 20 Hz.

## Reinforcement Learning
<p align="center">
  <img src=".github/images/SARSA_Visualization.png" width="240">
</p>
A SARSA (State–Action–Reward–State–Action) reinforcement learning algorithm was implemented in Python to identify vibration patterns that encourage safer navigation.

### Environment Setup
- 2D grid environment with four randomly placed obstacles.
- Agent movement modeled using social forces: a goal force directing the agent toward its destination and a belt force representing the effect of vibration feedback.

### States, Actions, and Rewards
- **States:** Obstacle positions within a forward-facing semicircular sensing region with a radius of 0.8 m.
- **Actions:** Four motors with four intensity levels, producing 256 possible vibration patterns.
- **Rewards:** Positive rewards for progress and goal completion, with penalties for collisions and distance traveled. 

### Training
The agent was trained over 10,000 episodes using SARSA to identify which vibration patterns maximized expected cumulative reward in each state. The learned policy is exported as a JSON vector.

### Unity and Hardware Integration
1. Unity identifies nearby obstacles and matches their positions to a corresponding state.
2. The policy vector determines the vibration pattern associated with that state.
3. The vibration pattern is decoded into four individual motor intensities and sent to the Arduino via serial communication.
4. The Arduino firmware adjusts each motor's vibration intensity using PWM.
5. The user moves in the VR environment in response to the vibration felt.

This process repeats in real time as obstacle positions and user movement change.

## Technology
C++ · Python · C# · Arduino · Unity · Autodesk EAGLE · Fusion 360 · Serial Communication · Reinforcement Learning (SARSA)

## Research and Development
This was completed as an independent research project under the mentorship of Dr. Alain Boldini at the New York Institute of Technology (NYIT).

I was responsible for end-to-end development, including:
- Custom PCB design and motor driver circuitry
- Haptic belt assembly and CAD modeling
- Arduino firmware and serial communication
- Unity VR environment and obstacle avoidance mechanics
- SARSA reinforcement learning and policy generation
- Hardware-software integration
- Experimental testing and data analysis
