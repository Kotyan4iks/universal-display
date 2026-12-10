# UD-005 Flash timing and control

- Description and affected modules. Edge startup via inherited CDP pipes timed out. A separate test captured a frame from the next cycle with repeat disabled. [[SWF Runtime]], [[Animation Renderer]].
- Root cause and dependencies. Edge 158 accepted the loopback CDP path. The independent renderer clock could begin a new root cycle before the Host ended the screenshot request.
- Reproduction and status. Run the media fixture suite with Ruffle 0.8.0. The failed run recorded a red/blue transition and a final unintended red frame. Resolved for the checked nominal timeline.
- Solution and test results. Keep browser isolation and domain checks with ephemeral loopback CDP. Clamp the virtual clock to the nominal cycle limit when repeat is off. The FWS and CWS fixtures and repeat, pause and input checks passed.
- Related changes and regression risks. See [[SWF Compatibility]]. ActionScript can alter its timeline and behavior. Repeat, interactivity and performance still depend on the specific file.
