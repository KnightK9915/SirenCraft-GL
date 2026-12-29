// Drives craft-solver-bench's own simulator over stdin/stdout, one game per process line protocol.
#![allow(dead_code, unused_imports)]
#[path = "../../bench/runner/src/sim/mod.rs"]
mod sim;
#[path = "../../bench/runner/src/rng.rs"]
mod rng;
#[path = "../../bench/runner/src/dataset.rs"]
mod dataset;
#[path = "../../bench/runner/src/protocol.rs"]
mod protocol;
use rng::{DEFAULT_ENV_SALT, EpisodeRng};
use sim::{Action, SimEngine, SimState};
use std::io::{BufRead, Write};
use std::str::FromStr;

fn main() {
    let file = std::env::args().nth(1).expect("dataset path");
    let wanted: u32 = std::env::args().nth(2).map_or(38247, |x| x.parse().expect("recipe id"));
    let ds = dataset::DatasetFile::load(std::path::Path::new(&file)).unwrap();
    let (i, recipe) = ds.recipes.iter().enumerate().find(|(_, r)| r.recipe_id == wanted).expect("recipe not in dataset");
    let opts = dataset::CaseResolutionOptions { profile: "era_bis".into(), max_steps: 250, force_specialist: false, condition_model_override: None, orb_model_override: Default::default() };
    let case = ds.resolve_recipe(i, recipe, &opts).unwrap();
    let (r, c) = (&case.recipe_spec, &case.crafter_spec);
    let mut out = std::io::stdout().lock();
    writeln!(out, "{}", serde_json::json!({"recipe": r, "crafter": c})).unwrap();
    out.flush().unwrap();
    let mut state = SimState::initial(r, c);
    let mut rng = EpisodeRng::from_seed(0);
    for line in std::io::stdin().lock().lines() {
        let line = line.unwrap();
        let (op, arg) = line.trim().split_once(' ').unwrap();
        let mut ok = true;
        if op == "start" {
            let ep: usize = arg.parse().unwrap();
            let seed = EpisodeRng::derive_seed(ds.seed_protocol.master_seed, &ds.seed_protocol.episode_seeds, r.recipe_id, &r.id, ep);
            let (env, _) = EpisodeRng::derive_isolated_seeds(DEFAULT_ENV_SALT, seed, &r.id, ep);
            rng = EpisodeRng::from_seed(env);
            state = SimState::initial(r, c);
        } else {
            match SimEngine::step_stochastic(&state, r, c, Action::from_str(arg).unwrap(), &mut rng) {
                Some(o) => { ok = o.succeeded; state = o.next_state; }
                None => { writeln!(out, "{}", serde_json::json!({"illegal": true})).unwrap(); out.flush().unwrap(); continue; }
            }
        }
        writeln!(out, "{}", serde_json::json!({"illegal": false, "succeeded": ok, "done": state.is_terminal(r), "completed": state.is_completed(r), "state": state})).unwrap();
        out.flush().unwrap();
    }
}
