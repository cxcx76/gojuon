# 日语五十音自学考试系统

自己可以默写五十音字母表，找出没记牢固的字母。

## 给大家直接使用

打开仓库根目录的 `index.html`。这是免注册版，不需要登录，也不需要启动服务器。

成绩保存在各自浏览器的本地存储里。换浏览器、换电脑，或清除浏览器数据后，成绩不会保留。

同一份页面也保存为 `五十音本地考试.html`。

## 第二版

当前公开页面是第二版。它替换了下午已经发布的第一版。相对第一版，新修改如下：

1. 在「开始」按钮旁边增加「网页输入」和「纸上默写」选择。打开页面时默认是「网页输入」。
2. 选中的一侧文字是蓝色，并带一点轻微发光；没选中的一侧是灰色。拨到另一边后，两边颜色对调。
3. 选「网页输入」时，空白框里可以输入答案。点「完成确定」后，填对的保持原样；填错或没填的换成正确文字，并显示为红底白字。
4. 选「纸上默写」时，空白框不能输入。点「完成确定」后只显示正确答案，仍由使用者点一下把错的标出来。
5. 提示按钮由「英语」改为「罗马音」。
6. 「错误排序」说明由「次数分开记录错的是英文、平假名还是片假名。」改为「次数分开记录错的是罗马音、平假名还是片假名。」表头「英文错次」改为「罗马音错次」。
7. 开始页说明由「提示给出一种写法，你在纸上默写另外两种。」改为「提示给出一种写法，另外两种可以在空白框里输入，也可以在纸上默写。」

## IIS 版

`IIS版` 文件夹是带注册登录的版本，后台是 ASP.NET，需要放在安装了 ASP.NET 4.x 的 IIS 上才能运行。GitHub 网页不能运行这个后台。部署方法见 `IIS版/IIS部署说明.txt`。

交付时的用户数据是空的，没有放入测试账号或测试成绩。

## 授权

作者：cxcx76

本工具供大家免费使用和学习。

未经作者同意，请勿将本工具作为自己的作品重新发布。

---

# Japanese Kana Self-Study Quiz

Write the Japanese kana chart from memory yourself, and find the letters you have not remembered firmly.

## Use it directly

Open `index.html` in the repository root. This is the version without registration. You do not need to log in, and you do not need to start a server.

Scores are saved in each browser's local storage. If you switch browsers, switch computers, or clear browser data, the scores will not be kept.

The same page is also saved as `五十音本地考试.html`.

## Version 2

The current public page is version 2. It replaces version 1, which was published in the afternoon. Compared with version 1, the new changes are:

1. Next to the 「开始」 button, a choice between 「网页输入」 and 「纸上默写」 was added. When the page opens, the default is 「网页输入」.
2. The selected side is blue, with a slight glow. The unselected side is gray. After switching to the other side, the two colors swap.
3. When 「网页输入」 is selected, answers can be typed in the blank boxes. After clicking 「完成确定」, correctly filled boxes stay as they are. Wrong or empty boxes are replaced with the correct text and shown as white text on a red background.
4. When 「纸上默写」 is selected, the blank boxes cannot be typed in. After clicking 「完成确定」, only the correct answers are shown, and the user still clicks a wrong one to mark it.
5. The hint button was changed from 「英语」 to 「罗马音」.
6. The 「错误排序」 explanation was changed from 「次数分开记录错的是英文、平假名还是片假名。」 to 「次数分开记录错的是罗马音、平假名还是片假名。」 The column header 「英文错次」 was changed to 「罗马音错次」.
7. The start-page explanation was changed from 「提示给出一种写法，你在纸上默写另外两种。」 to 「提示给出一种写法，另外两种可以在空白框里输入，也可以在纸上默写。」

## IIS version

The `IIS版` folder is the version with registration and login. The backend is ASP.NET, and it needs to be placed on IIS with ASP.NET 4.x installed in order to run. GitHub Pages cannot run this backend. See `IIS版/IIS部署说明.txt` for deployment.

The user data at delivery is empty. No test accounts or test scores were included.

## License

Author: cxcx76

This tool is free for everyone to use and study.

Without the author's permission, please do not republish this tool as your own work.
