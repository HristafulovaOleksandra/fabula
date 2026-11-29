import type { StreakDayState, Wallet, WeeklyGoal } from '../api/types'
import { daysLabel, pluralUk } from '../api/wallet'
import { Crystals, StreakFlame } from './Brand'
import styles from './StreakWeek.module.css'

const WEEKDAYS = ['Пн', 'Вт', 'Ср', 'Чт', 'Пт', 'Сб', 'Нд']

const DAY_TITLES: Record<StreakDayState, string> = {
  Done: 'Ціль виконано',
  Rescued: 'Пропущений день, серію відновлено',
  Missed: 'Пропущено',
  Today: 'Сьогодні',
  Future: 'Ще попереду',
}

function WeeklyGoalBar({ goal }: { goal: WeeklyGoal }) {
  const done = goal.rewarded || goal.done >= goal.target
  return (
    <div className={styles.weekly}>
      <div className={styles.weeklyHead}>
        <span>
          Тижнева ціль: {goal.target} {pluralUk(goal.target, 'різна історія', 'різні історії', 'різних історій')}
        </span>
        <span className={styles.reward}>
          {done ? 'виконано ' : ''}+<Crystals amount={goal.reward} />
        </span>
      </div>
      <div className={styles.weeklyTrack} role="progressbar" aria-valuemin={0} aria-valuemax={goal.target} aria-valuenow={goal.done}>
        <span style={{ width: `${(Math.min(goal.done, goal.target) / goal.target) * 100}%` }} />
      </div>
      <span className={styles.weeklyCount}>
        {Math.min(goal.done, goal.target)} / {goal.target} цього тижня
      </span>
    </div>
  )
}

export function StreakWeek({ wallet }: { wallet: Wallet }) {
  const { streak } = wallet
  return (
    <div className={styles.streakCard}>
      <div className={styles.main}>
        <StreakFlame lit={streak.playedToday} size={72} />
        <div>
          <b className={styles.days}>{daysLabel(streak.current)}</b>
          <span className={styles.caption}>щоденна серія</span>
        </div>
      </div>
      <ol className={styles.week}>
        {wallet.week.map((day, index) => (
          <li
            key={day.date}
            className={`${styles.day} ${styles[day.state.toLowerCase()]} ${day.isToday ? styles.today : ''}`}
            title={DAY_TITLES[day.state]}
          >
            <StreakFlame lit={day.state === 'Done' || day.state === 'Rescued'} size={30} />
            <span>{WEEKDAYS[index]}</span>
          </li>
        ))}
      </ol>
      <p className={styles.goal}>
        {streak.playedToday ? (
          'Сьогоднішню ціль виконано — вогник горить.'
        ) : (
          <>
            Пройди історію або дай {wallet.dailyGoalQuizAnswers} відповідей у тесті словника, щоб вогник загорівся{' '}
            <span className={styles.reward}>
              +<Crystals amount={wallet.dailyGoalReward} />
            </span>
            {wallet.quizAnswersToday > 0 && (
              <span className={styles.progress}>
                {' '}
                (тест: {wallet.quizAnswersToday} / {wallet.dailyGoalQuizAnswers})
              </span>
            )}
          </>
        )}
      </p>
      <WeeklyGoalBar goal={wallet.weeklyGoal} />
      {streak.longest > 0 && <p className={styles.longest}>Найдовша серія: {daysLabel(streak.longest)}</p>}
    </div>
  )
}
