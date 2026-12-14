# Unlimited TickTick with fixed workflow.yml

# Installation
i've recently modified the workflow file to automatically scan the site's exe once per day and patch if a new update is detected, so the easiest approach is just to download the latest patched builds available on the Releases page > right click on the ticktick desktop icon > open file location > overwrite the existing exe with the patched one in dir

pr for the original repo may come soon


# Building 
1. **Fork this repository** using the fork button on the top right.
2. Go to the **Actions** tab on your newly forked repository. If prompted, click the button to enable workflows.
3. On the left sidebar under "All workflows", click on **Build Patched TickTick**.
4. Click the **Run workflow** button on the right side.
5. Provide a direct URL to your original `TickTick.exe` file
    - **⚠️Installed exe from program file, not the installer**
    - **⚠️ You can upload it to [filebin.net](https://filebin.net), or any other hosting service that gives a direct download link (e.g. not going to work with Google Drive)**
    - **⚠️ You might need to rename the .exe part to .ANYTHING to upload it in those online services, the script will automatically rename it to exe.**
7. Click **Run workflow** and wait for the build to finish.
8. Go to the **Releases** section on the right side of your repository's main page. You will find a new **Draft release** containing your `TickTick_Patched.zip` file ready to download.
9. Download the ZIP, extract the `TickTick_Patched.exe` file, and replace your original `TickTick.exe` located in your TickTick installation folder (usually `C:\Program Files (x86)\TickTick`).




## Disclaimer

This repository is provided for informational and educational purposes only.
