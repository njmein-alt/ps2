// Ps2Transaction.cs - lets a YES/NO question wait for the player.
//
// The engine asks YES/NO in the middle of a call and needs the answer at once.
// Instead of splitting those events, a call that may ask runs as follows:
//
//   1. Save the game state and run the call.
//   2. If it reaches a question with no answer yet, stop it there, put the saved
//      state back and wait. Messages sent before the question were delivered.
//   3. When the player answers, run the same call again from the saved state with
//      the answers so far. The engine is deterministic, so it follows the same
//      path; the sounds and messages already delivered are not delivered again.
//
// The call therefore takes effect only once, when it has all its answers. While
// it waits, the game state is as it was before the call: do not change it.
using System;
using System.Collections.Generic;

namespace PhantasyStar2
{
    public sealed class Ps2Transaction
    {
        sealed class NeedAnswer : Exception { }

        readonly Ps2Game game;
        readonly Ps2Game saved = new Ps2Game();
        readonly List<bool> answers = new List<bool>();
        Func<int> call;
        bool running;
        int asked;          // questions reached in this pass
        int events;         // sounds, messages and battle beats sent in this pass
        int delivered;      // how many of them the host has already had

        public Ps2Transaction(Ps2Game game) { this.game = game; }

        /// <summary>A question is waiting for <see cref="Answer"/>.</summary>
        public bool Waiting { get; private set; }

        /// <summary>The return value of the last call that finished.</summary>
        public int Result { get; private set; }

        /// <summary>Runs a call that may ask. True if it finished; false if a question is waiting.</summary>
        public bool Run(Func<int> action)
        {
            if (running || Waiting) throw new InvalidOperationException("a call is already running or waiting for an answer");
            call = action ?? throw new ArgumentNullException(nameof(action));
            answers.Clear();
            delivered = 0;
            saved.CopyFrom(game);
            return Pass();
        }

        /// <summary>Answers the waiting question. True if the call finished; false if it asked again.</summary>
        public bool Answer(bool yes)
        {
            if (!Waiting) throw new InvalidOperationException("no question is waiting");
            Waiting = false;
            answers.Add(yes);
            return Pass();
        }

        /// <summary>Drops a waiting call; the state stays as it was before it (new game, load).</summary>
        public void Cancel()
        {
            Waiting = false;
            call = null;
        }

        bool Pass()
        {
            asked = 0;
            events = 0;
            running = true;
            try
            {
                Result = call();
                call = null;
                return true;
            }
            catch (NeedAnswer)
            {
                game.CopyFrom(saved);
                Waiting = true;
                return false;
            }
            catch
            {
                call = null;
                throw;
            }
            finally { running = false; }
        }

        /// <summary>For the engine's yes_no callback.</summary>
        public bool OnQuestion()
        {
            if (!running)
                throw new InvalidOperationException("the engine asked YES/NO outside Run(): start calls that can ask through Ps2Session.Run");
            if (asked < answers.Count) return answers[asked++];
            throw new NeedAnswer();
        }

        /// <summary>For every other callback: true if the host has not had this one yet.</summary>
        public bool ShouldDeliver()
        {
            if (!running) return true;
            if (events++ < delivered) return false;
            delivered++;
            return true;
        }
    }
}
