// A file dropped anywhere in the web view otherwise replaces the app with that file.
window.addEventListener("dragover", event => event.preventDefault());
window.addEventListener("drop", event => event.preventDefault());
