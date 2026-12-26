import itertools
import json
import math
import random
from collections import defaultdict

import matplotlib.pyplot as plt
import numpy as np

# Environment + Grid
DT = 0.2
AGENT_SPEED = 1.0
TAU = 1.3

X_MIN, X_MAX = -2.6, 2.6
Y_MIN, Y_MAX = 0.0, 10.0
GOAL = np.array([0.0, 10.0])

GRID = 0.2
R_DOTS = 4
R_METERS = R_DOTS * GRID  # 0.8 m sensing radius

ACTUATOR_ANGLES = [0, 60, 120, 180]
BELT_COEFFS = [1.0, 1.0, 1.0, 1.0]
BETA = 1

COLLISION_RADIUS = 0.12
GOAL_RADIUS = 0.2

# Grid Helpers
def clip_to_frame(p):
    return np.array([np.clip(p[0], X_MIN, X_MAX),
                     np.clip(p[1], Y_MIN, Y_MAX)])

def snap_to_dot(p):
    return np.round(p / GRID) * GRID

def angle_to_vector(deg):
    rad = np.deg2rad(deg + 180)  # flipped for "push-away" logic
    return np.array([np.cos(rad), np.sin(rad)])

E_DIRS = [angle_to_vector(a) for a in ACTUATOR_ANGLES]

def all_grid_dots():
    xs = np.arange(X_MIN, X_MAX + 1e-9, GRID)
    ys = np.arange(Y_MIN, Y_MAX + 1e-9, GRID)
    return np.array([(x, y) for y in ys for x in xs])
ALL_DOTS = all_grid_dots()

def semicircle_dot_indices(agent_pos, heading_vec):
    ax, ay = agent_pos
    hx, hy = heading_vec
    heading_angle = np.arctan2(hy, hx)
    idxs = []
    for i, (x, y) in enumerate(ALL_DOTS):
        rel = np.array([x - ax, y - ay])
        dist = np.linalg.norm(rel)
        if dist <= R_METERS + 1e-12:
            ang_rel = np.arctan2(rel[1], rel[0])
            ang_diff = (ang_rel - heading_angle + 2*np.pi) % (2*np.pi)
            if ang_diff <= np.pi/2 or ang_diff >= 3*np.pi/2:
                idxs.append(i)
    return idxs

# Obstacles
def random_obstacles(n=4, min_sep=0.3, cluster_prob=0.3):
    """
    30% of the time: place 3 obstacles, one per forward quadrant (0°, 60°, 120°),
    within the sensing radius sector, and the 4th randomly anywhere else.
    """
    obs = []
    if random.random() < cluster_prob:
        angles = [0, 60, 120]

        base_y = np.random.uniform(3, 7)  # distance forward from origin
        for ang in angles:
            rad = np.deg2rad(ang)
            r = np.random.uniform(0.5 * R_METERS, 0.9 * R_METERS)
            x = r * np.cos(rad)
            y = r * np.sin(rad)
            cand = np.array([x, y + base_y])
            cand += np.random.uniform(-0.1, 0.1, size=2)
            cand = snap_to_dot(clip_to_frame(cand))
            if all(np.linalg.norm(cand - o) >= GRID * 1.0 for o in obs):
                obs.append(cand)

        # Add one random obstacle anywhere else in environment
        tries = 0
        while len(obs) < n and tries < 2000:
            tries += 1
            cand = np.array([
                np.random.uniform(X_MIN + 0.2, X_MAX - 0.2),
                np.random.uniform(Y_MIN + 0.2, Y_MAX - 0.2)
            ])
            if np.linalg.norm(cand - np.array([0.0, 0.0])) < 0.6: continue
            if all(np.linalg.norm(cand - o) >= min_sep for o in obs):
                obs.append(snap_to_dot(cand))
    else:
        # Standard scattered mode
        tries = 0
        while len(obs) < n and tries < 2000:
            tries += 1
            cand = np.array([
                np.random.uniform(X_MIN + 0.2, X_MAX - 0.2),
                np.random.uniform(Y_MIN + 0.2, Y_MAX - 0.2)
            ])
            if np.linalg.norm(cand - np.array([0.0, 0.0])) < 0.6: continue
            if np.linalg.norm(cand - GOAL) < 0.6: continue
            if all(np.linalg.norm(cand - o) >= min_sep for o in obs):
                obs.append(snap_to_dot(cand))
    return obs


# Forces
def compute_goal_force(pos, vel):
    to_goal = GOAL - pos
    d = np.linalg.norm(to_goal)
    if d < GOAL_RADIUS:
        return np.zeros(2)
    desired_dir = to_goal / d
    desired_vel = AGENT_SPEED * desired_dir
    return (desired_vel - vel) / TAU

def compute_belt_force(pos, vel, action):
    a = np.array(action, dtype=float) / 3.0
    vnorm = np.linalg.norm(vel)
    e_curr = vel / (vnorm + 1e-8) if vnorm > 0 else np.array([0.0, 1.0])
    F = np.zeros(2)
    for i, e_i in enumerate(E_DIRS):
        ci = e_i - e_curr
        F += BELT_COEFFS[i] * a[i] * ci
    return F

# Forward-Semicircle Gate
def something_in_range(pos, vel, obstacles):
    vnorm = np.linalg.norm(vel)
    heading = vel/(vnorm+1e-8) if vnorm>0 else np.array([0.0,1.0])
    for ob in obstacles:
        rel = ob - pos
        dist = np.linalg.norm(rel)
        if dist <= R_METERS+1e-12:
            cos_angle = np.dot(heading, rel)/(np.linalg.norm(rel)+1e-8)
            if cos_angle>0: return True
    return False

# State Encoding
def nCk(n,k): return math.comb(n,k) if 0<=k<=n else 0

def rank_combination(comb,K):
    rank, m, start = 0, len(comb), 0
    for i,v in enumerate(comb):
        for x in range(start,v):
            rank += nCk(K-1-x, m-1-i)
        start = v+1
    return rank

def encode_state(agent_pos, vel, obstacles):
    vnorm = np.linalg.norm(vel)
    heading = vel / (vnorm + 1e-8) if vnorm > 0 else np.array([0.0, 1.0])
    semi_idxs = semicircle_dot_indices(agent_pos, heading)
    K = len(semi_idxs)
    occ_local = []

    for ob in obstacles:
        if np.linalg.norm(ob - agent_pos) <= R_METERS + 1e-12:
            if K > 0:
                dists = np.linalg.norm(ALL_DOTS[semi_idxs] - ob, axis=1)
                j = int(np.argmin(dists))
                if dists[j] <= GRID * 0.5 + 1e-12:
                    occ_local.append(j)

    # Limit to at most 3 unique obstacle positions
    occ_local = sorted(set(occ_local))[:3]

    m = len(occ_local)
    if m == 0:
        return 0

    # Offset by states with fewer obstacles
    base = sum(math.comb(K, i) for i in range(m))

    rank = 0
    start = 0
    for i, v in enumerate(occ_local):
        for x in range(start, v):
            rank += math.comb(K - 1 - x, m - 1 - i)
        start = v + 1

    obstacle_code = base + rank
    return obstacle_code

# Environment Step
def env_step(pos, vel, obstacles, action, prev_colliding=False):
    F_goal=compute_goal_force(pos,vel)
    active=something_in_range(pos,vel,obstacles)
    F_belt=compute_belt_force(pos,vel,action) if active else np.zeros(2)
    F_total=F_goal+BETA*F_belt

    vel=vel+F_total*DT
    spd=np.linalg.norm(vel)
    if spd>0: vel=AGENT_SPEED*(vel/spd)
    if vel[1] < 0:
        vel[1] = 0
    new_pos=snap_to_dot(clip_to_frame(pos+vel*DT))

    colliding_now=any(np.linalg.norm(new_pos-ob)<COLLISION_RADIUS for ob in obstacles)
    new_collision=colliding_now and not prev_colliding
    step_collisions=1 if new_collision else 0
    at_goal=np.linalg.norm(GOAL-new_pos)<GOAL_RADIUS

    reward=-500*step_collisions
    step_dist=np.linalg.norm(new_pos-pos)
    reward-=5*step_dist
    progress=np.dot((GOAL-pos),vel)/(np.linalg.norm(GOAL-pos)+1e-8)
    reward+=8*progress
    done=False
    if at_goal:
        reward+=200; new_pos,vel,done=GOAL.copy(),np.zeros(2),True
    return new_pos,vel,reward,done,at_goal,step_collisions,colliding_now,active



# SARSA Agent
class SarsaAgent:
    def __init__(self,n_actions,epsilon=0.3,alpha=0.15,gamma=0.99):
        self.n_actions=n_actions; self.epsilon=epsilon; self.alpha=alpha; self.gamma=gamma
        self.Q=defaultdict(float)

    def select_action(self,s,greedy=False):
        if not greedy and random.random()<self.epsilon:
            return random.randrange(self.n_actions)
        return max(range(self.n_actions), key=lambda a:self.Q[(s,a)], default=0)

    def update(self,s,a,r,s2,a2,done):
        q=self.Q[(s,a)]
        target=r if done else r+self.gamma*self.Q[(s2,a2)]
        self.Q[(s,a)]=q+self.alpha*(target-q)

    def extract_policy(self):
        policy={}
        for (s,a),q in self.Q.items():
            if s not in policy or q>self.Q[(s,policy[s])]:
                policy[s]=a
        return policy


# Evaluation
def evaluate_policy(agent, policy, n_tests=500, visualize_runs=3):
    total_collisions = 0
    successful_runs = 0

    for t in range(n_tests):
        pos, vel = np.array([0.,0.]), np.array([0.,0.])
        obstacles = random_obstacles(4)
        collisions = 0

        for step in range(400):
            s = encode_state(pos, vel, obstacles)
            a_idx = policy[s] if s in policy else random.randrange(N_ACTIONS)
            act = ALL_ACTIONS[a_idx]
            pos, vel, _, done, goal, step_coll, prev_coll, active = env_step(pos, vel, obstacles, act, False)
            collisions += step_coll
            if done:
                break

        total_collisions += collisions
        if collisions == 0 and goal:
            successful_runs += 1

        # Visualize first few runs
        if t < visualize_runs:
            visualize_run(t, obstacles, policy)

    avg_collisions = total_collisions / n_tests
    success_rate = 100 * successful_runs / n_tests
    print("=== Policy Evaluation ===")
    print(f"Total tests: {n_tests}")
    print(f"Total collisions: {total_collisions}")
    print(f"Average collisions per run: {avg_collisions:.3f}")
    print(f"Success rate (collision-free goal completion): {success_rate:.1f}%")

# Visualization Helper
def visualize_run(run_id, obstacles, policy):
    pos, vel = np.array([0.,0.]), np.array([0.,0.])
    path = [pos.copy()]
    fig, ax = plt.subplots(figsize=(5,10))
    plt.title(f"Run {run_id+1}: Policy Visualization")

    xs = np.arange(X_MIN, X_MAX + 1e-9, GRID)
    ys = np.arange(Y_MIN, Y_MAX + 1e-9, GRID)
    for y in ys:
        ax.scatter(xs, [y]*len(xs), s=1, color="lightgray")

    ob = np.array(obstacles)
    ax.scatter(ob[:,0], ob[:,1], marker="x", s=60, color="red", label="Obstacles")
    ax.scatter([0],[0],color="black",s=40,label="Start")
    ax.scatter([GOAL[0]],[GOAL[1]],color="green",s=40,label="Goal")
    path_line, = ax.plot([],[],color="blue",linewidth=2,label="Path")
    ax.set_xlim(X_MIN-0.1,X_MAX+0.1)
    ax.set_ylim(Y_MIN-0.1,Y_MAX+0.1)
    ax.set_aspect("equal",adjustable="box")
    ax.legend(loc="upper right")

    for step in range(250):
        s = encode_state(pos, vel, obstacles)
        a_idx = policy[s] if s in policy else random.randrange(N_ACTIONS)
        act = ALL_ACTIONS[a_idx]
        pos, vel, _, done, goal, step_coll, prev_coll, active = env_step(pos, vel, obstacles, act, False)
        path.append(pos.copy())

        p = np.array(path)
        path_line.set_data(p[:,0], p[:,1])

        vnorm = np.linalg.norm(vel)
        heading = vel / (vnorm + 1e-8) if vnorm>0 else np.array([0.,1.])
        h_ang = np.arctan2(heading[1], heading[0])
        th = np.linspace(-np.pi/2, np.pi/2, 60)
        scx = pos[0] + R_METERS * np.cos(th + h_ang)
        scy = pos[1] + R_METERS * np.sin(th + h_ang)
        color = "red" if active else "gray"
        if step == 0:
            semi_line, = ax.plot(scx, scy, color=color, alpha=0.4, linewidth=1)
        else:
            semi_line.set_data(scx, scy)
            semi_line.set_color(color)
        fig.canvas.draw()
        fig.canvas.flush_events()
        plt.pause(0.03)
        if done:
            break
    plt.ioff()
    plt.show()

# Training + Testing
LEVELS = [0,1,2,3]
ALL_ACTIONS = [(a0,a1,a2,a3)
               for a0 in LEVELS
               for a1 in LEVELS
               for a2 in LEVELS
               for a3 in LEVELS]
N_ACTIONS = len(ALL_ACTIONS)

def visualize_semicircle_indices_clean():
    plt.figure(figsize=(6,6))
    agent_pos = np.array([0., 0.])
    heading = np.array([0., 1.])  # facing upward
    semi_idxs = semicircle_dot_indices(agent_pos, heading)

    xs, ys = [], []
    for i, idx in enumerate(semi_idxs):
        dot = ALL_DOTS[idx]
        xs.append(dot[0])
        ys.append(dot[1])
        plt.scatter(dot[0], dot[1], color="grey")
        plt.text(dot[0]+0.03, dot[1], f"{i}", fontsize=9, color="black")

    # Sensing boundary
    R = R_METERS
    theta = np.linspace(0, np.pi, 200)  # upper semicircle only
    arc_x = agent_pos[0] + R * np.cos(theta)
    arc_y = agent_pos[1] + R * np.sin(theta)
    plt.plot(arc_x, arc_y, 'r--', linewidth=2, label=f"Sensing radius = {R:.2f} m")

    plt.scatter(agent_pos[0], agent_pos[1], color="blue", s=80, label="Agent")

    plt.title("Semicircle Dot Indices (0–28)")
    plt.xlabel("X position (m)")
    plt.ylabel("Y position (m)")
    plt.axis("equal")
    plt.legend()
    plt.show()


def decode_state_indices(K=29, max_obs=3):
    """Return mapping: {state_id: [dot_indices]}"""
    mapping = {}
    state = 0
    for m in range(max_obs + 1):
        for combo in itertools.combinations(range(K), m):
            mapping[state] = list(combo)
            state += 1
    return mapping


if __name__=="__main__":
    np.random.seed(1); random.seed(1)
    agent = SarsaAgent(N_ACTIONS)
    EPISODES = 10000

    print("Training SARSA agent...")
    for ep in range(EPISODES):
        pos, vel = np.array([0.,0.]), np.array([0.,0.])
        obstacles = random_obstacles(4)
        s = encode_state(pos, vel, obstacles)
        a = agent.select_action(s)
        for step in range(400):
            act = ALL_ACTIONS[a]
            pos2, vel2, r, done, goal, step_coll, prev_coll, active = env_step(pos, vel, obstacles, act, False)
            s2 = encode_state(pos2, vel2, obstacles)
            a2 = agent.select_action(s2)
            agent.update(s, a, r, s2, a2, done)
            pos, vel, s, a = pos2, vel2, s2, a2
            if done:
                break
        if (ep+1) % 100 == 0:
            print(f"Episode {ep+1}")

    print("Training complete.")
    policy = agent.extract_policy()
    
    evaluate_policy(agent, policy, n_tests=500, visualize_runs=4)

    max_state = max(policy.keys())
    policy_vector = np.zeros(max_state + 1, dtype=int)

    for s, a in policy.items():
        policy_vector[s] = a

    zero_action_idx = ALL_ACTIONS.index((0, 0, 0, 0))
    policy_vector[0] = zero_action_idx

    print("\nPolicy vector stats:")
    print(" - Total states:", len(policy))
    print(" - Max state index:", max_state)
    print(" - First 10 entries:", policy_vector[:10])

    visualize_semicircle_indices_clean()

    # Export policy for Unity
    policy_data = {
        "policy_vector": policy_vector.tolist(),
        "total_states": int(len(policy)),
        "max_state_index": int(max_state),
        "action_space_size": len(ALL_ACTIONS)
    }

    with open("policy_vector.json", "w") as f:
        json.dump(policy_data, f, indent=2)

    print("Saved policy vector to policy_vector.json")
