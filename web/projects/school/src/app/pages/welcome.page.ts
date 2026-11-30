import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Crumbs } from '../components/crumbs';
import { ProgressService } from '../progress.service';
import { SyllabusService } from '../syllabus.service';

type LegStatus = 'complete' | 'current' | 'open';

interface Leg {
  mark: string;
  title: string;
  text: string;
  status: LegStatus;
  count?: string;
}

/** About the student's own set-up, so it belongs to the school and not to a course. */
const SIM_SETUP: string[] = [
  'Axes: elevator, aileron, rudder, throttle, and the left and right toe brakes.',
  'Elevator trim, on a wheel or two buttons.',
  'Flaps with detents at 0, 10, 20, and 30.',
  'Views: up, down at the instruments, left, and right. A rear view helps in the pattern.',
  'One eye position for every flight, so the picture over the nose is always the same.',
  'Head tracking, if you have it, to keep the runway in sight through the turn to final.',
];

@Component({
  selector: 'app-welcome',
  styleUrl: './welcome.page.scss',
  imports: [RouterLink, Crumbs],
  template: `
    <app-crumbs [trail]="[{ label: 'Home', link: '/' }, { label: 'Getting started' }]" />
    <header class="page-head">
      <p class="eyebrow">Getting started</p>
      <h1>Learn to fly, from your first flight</h1>
      <p class="lede">Positive Rate is a flight school for the X-Plane simulator. It takes you from never having touched the controls@if (about?.goal; as goal) { {{ goal }}}, the same way a real student learns. The name is the call made just after liftoff, once the instruments confirm the aircraft is climbing.</p>
      <div class="welcome-cta">
        @if (progress.nextUp(); as next) {
          <a class="primary" [routerLink]="progress.doneCount() ? ['/exercises', next.id] : '/plan'">{{ progress.doneCount() ? 'Continue: ' + next.title : 'See the flight plan' }}</a>
        } @else {
          <a class="primary" routerLink="/plan">See the flight plan</a>
        }
        <span class="muted small">{{ progress.doneCount() }} of {{ progress.total }} lessons done</span>
      </div>
    </header>

    <section>
      <h2>What this is</h2>
      <p>While you fly in X-Plane, the school watches your flight, tells you what to do next by voice, and afterwards shows how you did against a standard.</p>
      <p>You don’t need to know anything about aviation. You fly from the first lesson, and each lesson briefs you on what you are about to fly.</p>
      <p class="note"><b>This is a simulator course.</b> It does not count toward a real pilot certificate, and it’s no substitute for a certified flight instructor if you go on to fly a real aircraft. The procedures are real ones, and they are taught as such.</p>
    </section>

    <section>
      <h2>Fly where you like</h2>
      <p>No lesson sends you to a particular place. Load the sim at any airport with a runway on land: the school finds the runway you are using and grades your takeoffs, patterns, and landings on it. Everything else is flown in the air, wherever you are.</p>
    </section>

    <section>
      <h2>An instructor in the right seat</h2>
      <p>For the most realism, fly a lesson as you would with an instructor beside you:</p>
      <ol class="steps">
        <li>Start cold and dark on a parking spot, at an airport of your choice, in the weather of the day. Connect to VATSIM if you wish.</li>
        <li>Preflight, start the engine, taxi, do the run-up, take off, and climb to a safe altitude.</li>
        <li>Open the lesson and press Begin exercise. The instructor calls each step, and you practice it until it is passed.</li>
        <li>End the recording, fly back, land, and park where you started.</li>
      </ol>
      <p>A lesson can be begun at any point of a flight, a cross-country included.</p>
      <p class="note"><b>Reposition and begin</b> and <b>Set the weather</b> are shortcuts. They save the flight out and back, and they carry you until the course has taught you to take off and land. A few lessons are best flown in the weather the school sets, such as turbulence or a crosswind of a given strength.</p>
    </section>

    <section>
      <h2>Your career path</h2>
      @if (about?.path; as path) { <p class="muted">{{ path }}</p> }
      <ol class="career">
        @for (l of legs(); track l.title) {
          <li [class.complete]="l.status === 'complete'" [class.current]="l.status === 'current'">
            <span class="fix mono">{{ l.mark }}</span>
            <div class="body">
              <div class="head"><a [routerLink]="['/plan', l.mark]"><b>{{ l.title }}</b></a>@if (l.count) { <span class="mono muted small">{{ l.count }}</span> }</div>
              <p class="muted small">{{ l.text }}</p>
            </div>
          </li>
        }
        @for (n of about?.after; track n.title) {
          <li class="later">
            <span class="fix mono">→</span>
            <div class="body">
              <div class="head"><b>{{ n.title }}</b></div>
              <p class="muted small">{{ n.text }}</p>
            </div>
          </li>
        }
      </ol>
    </section>

    <section>
      <h2>More courses</h2>
      <p>More courses are in the course catalog on the <a class="inline" routerLink="/courses">Courses</a> page: download one there, and switch between your courses at any time. Your flights and progress are kept in each.</p>
    </section>

    <section>
      <h2>What you need</h2>
      <ul class="plain">
        <li>X-Plane 12, version 12.1.1 or newer, on this computer.</li>
        <li>The {{ aircraft }} in X-Plane.</li>
        <li>A joystick or yoke with a throttle. Rudder pedals are strongly recommended, because rudder is one of the first things you’ll learn.</li>
        <li>Speakers or headphones, for the voice instructor.</li>
      </ul>
    </section>

    <section>
      <h2>Getting ready</h2>
      <ol class="steps">
        <li>In X-Plane’s settings, assign your controls and views, as listed under Sim setup.</li>
        <li>Start a flight in the {{ aircraft }}, parked at any airport, in weather fit for visual flight.</li>
        <li>Keep the school open on a second screen, a tablet, or behind the simulator.</li>
        <li>Open your first lesson. It says so when the simulator is not connected.</li>
      </ol>
      <p class="note"><b>Not connecting?</b> X-Plane must be running on the same computer as the school. The school looks for your X-Plane folder by itself. If it can’t find it, set it in <a class="inline" routerLink="/profile">Profile</a>.</p>
    </section>

    <section>
      <h2>Sim setup</h2>
      <ul class="plain">
        @for (line of simSetup; track line) { <li>{{ line }}</li> }
      </ul>
    </section>

    <section>
      <h2>How a lesson works</h2>
      <ol class="steps">
        <li><b>Brief.</b> Every lesson starts with a short briefing: a few sentences on what you are going to fly.</li>
        <li><b>Begin.</b> Press Begin exercise from where you are, or Reposition and begin to be placed for it.</li>
        <li><b>Fly.</b> The instructor calls each step. Most lessons are flown in parts, one maneuver each.</li>
        <li><b>Tries.</b> Every try is graded. Its score is said, and the next try starts by itself: the same part after a fail, the next part after a pass.</li>
        <li><b>Debrief.</b> Press End and debrief to see how each part went, with charts and a replay of your flight.</li>
        <li><b>Move on.</b> A lesson is passed when every part is passed in one recording, and the next one opens. A recording can be continued another day.</li>
        <li><b>Higher levels.</b> A passed lesson can be flown again at tighter limits, level by level. The course asks only for the pass.</li>
      </ol>
      <p class="note">Two kinds of lesson: <b>demonstrations</b> show you one effect at a time, and <b>maneuvers</b> are procedures flown to a standard. If grading feels too harsh at first, choose a more forgiving profile in <a class="inline" routerLink="/profile">Profile</a>. You can also turn off locking there, to open every exercise.</p>
    </section>

    <section>
      <h2>A few words you’ll hear</h2>
      <dl>
        <dt>Pitch</dt><dd>The nose moving up or down.</dd>
        <dt>Bank</dt><dd>The wings tilting left or right.</dd>
        <dt>Yaw</dt><dd>The nose swinging left or right. The rudder pedals control it.</dd>
        <dt>Knots</dt><dd>Aviation’s unit of speed, a little faster than miles per hour.</dd>
        <dt>Trim</dt><dd>A small control that holds the nose where you’ve set it, so you don’t have to.</dd>
        <dt>Flaps</dt><dd>Wing panels that extend for slow flight and landing.</dd>
        <dt>Stall</dt><dd>When the wing stops producing enough lift, because it meets the air at too steep an angle. It has nothing to do with the engine.</dd>
        <dt>The ball</dt><dd>A small ball on the panel that shows whether rudder and turn are balanced.</dd>
        <dt>Traffic pattern</dt><dd>The standard rectangular path around a runway for arriving and departing.</dd>
      </dl>
    </section>
  `,
})
export class WelcomePage {
  private readonly syllabus = inject(SyllabusService);
  protected readonly aircraft = this.syllabus.aircraftName;
  protected readonly simSetup = SIM_SETUP;
  protected readonly about = this.syllabus.course.welcome;
  protected readonly progress = inject(ProgressService);

  protected readonly legs = computed<Leg[]>(() => {
    const currentStage = this.progress.nextUp()?.stage;
    return this.syllabus.stages.map((s) => {
      const all = this.syllabus.exercises.filter((e) => e.stage === s.number);
      const done = all.filter((e) => this.progress.isDone(e.id)).length;
      const status: LegStatus = done === all.length ? 'complete' : s.number === currentStage ? 'current' : 'open';
      return { mark: String(s.number), title: s.title, text: s.summary, status, count: `${done}/${all.length}` };
    });
  });
}
