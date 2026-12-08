# Bark Park

A Mastodon client for Windows, made to work for everyone: screen reader users and sighted users alike.

## Version 0.3

- Sign in to your Mastodon server (you type your password on the server's own web page, never in Bark Park).
- Read your home timeline.
- Choose in the View menu how times are shown: relative (the default), clock time and date, or both.
- Choose in the View menu whether the newest posts are on top (the default) or at the bottom.

## Keys

- Up and Down arrows: move through posts.
- Enter: read the full post. Escape: go back to the list.
- F5: fetch new posts.
- Control+O: load older posts.
- Control+Enter: open the post in your web browser.
- Control+N: sign in.
- F1: list of keys.

## Building

Run `./build.sh` (needs Mono and NSIS). The installer is written to `dist/`.
